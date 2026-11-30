/*
 * ReflectorNet
 * Author: Ivan Murzak (https://github.com/IvanMurzak)
 * Copyright (c) 2025 Ivan Murzak
 * Licensed under the Apache License, Version 2.0. See LICENSE file in the project root for full license information.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using com.IvanMurzak.ReflectorNet.Utils;
using Xunit;

namespace com.IvanMurzak.ReflectorNet.Tests
{
    public class FacadeTests
    {
        static readonly Assembly Facade = Assembly.Load("ReflectorNet");

        // ── the assembly ───────────────────────────────────────────────────────────────────

        static IEnumerable<(string type, string where)> PublicTypes() => File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "PublicTypes-5.7.0.txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split(' '))
            .Select(l => (l[0], l[1]));

        [Fact]
        public void EveryPublicTypeOf570_IsForwardedOrKnownToBeRemoved()
        {
            foreach (var (type, where) in PublicTypes())
            {
                var found = Facade.GetType(type)?.Assembly.GetName().Name ?? "removed";
                Assert.True(found == where, $"{type}: expected {where}, is {found}");
            }
        }

        [Fact]
        public void TheListIsThe570Assembly()
        {
            using var old = Compat.With570("net8.0");
            Assert.Equal(
                old.LoadFromAssemblyName(new AssemblyName("ReflectorNet")).GetExportedTypes().Select(t => t.FullName).OrderBy(n => n, StringComparer.Ordinal),
                PublicTypes().Select(t => t.type).OrderBy(n => n, StringComparer.Ordinal));
        }

        [Fact]
        public void TheFacadeHasNoTypesOfItsOwn()
        {
            // Compiler-generated helpers are not public and not ours.
            Assert.DoesNotContain(Facade.GetTypes(), t => t.Namespace?.StartsWith("com.IvanMurzak", StringComparison.Ordinal) == true);
            Assert.Equal(PublicTypes().Count(t => t.where != "removed"), Facade.GetForwardedTypes().Length);
        }

        [Fact]
        public void TheIdentityIsThatOf570()
        {
            var name = Facade.GetName();
            Assert.Equal("ReflectorNet", name.Name);
            Assert.Empty(name.GetPublicKeyToken()!);
            Assert.True(name.Version >= new Version(5, 7, 0, 0), $"{name.Version}: a reference to 5.7.0.0 binds only to the same or a newer version");
        }

        [Fact]
        public void UnitysFacade_ForwardsWhatItsFrameworkHas()
        {
            using var file = new PEReader(File.OpenRead(Metadata("UnityFacade")));
            var facade = file.GetMetadataReader();
            Assert.Single(facade.TypeDefinitions); // <Module>
            string Name(StringHandle scope, StringHandle name) => facade.GetString(scope).Length == 0 ? facade.GetString(name) : facade.GetString(scope) + "." + facade.GetString(name);
            var forwarded = facade.ExportedTypes.Select(facade.GetExportedType)
                .Where(t => t.Implementation.Kind == HandleKind.AssemblyReference)
                .Select(t => Name(t.Namespace, t.Name) + " " + facade.GetString(facade.GetAssemblyReference((AssemblyReferenceHandle)t.Implementation).Name));

            using var old = Compat.With570("netstandard2.1");
            var inUnity = old.LoadFromAssemblyName(new AssemblyName("ReflectorNet")).GetExportedTypes().Select(t => t.FullName!).ToHashSet();
            Assert.Equal(
                PublicTypes().Where(t => t.where != "removed" && !t.type.Contains('+') && inUnity.Contains(t.type)).Select(t => t.type + " " + t.where).OrderBy(n => n, StringComparer.Ordinal),
                forwarded.OrderBy(n => n, StringComparer.Ordinal));
        }

        // Binary compatibility member by member: what is gone is what uses the object layer.
        [Theory]
        [InlineData("netstandard2.1")]
        [InlineData("net8.0")]
        public void EveryMemberOfAForwardedType_IsStillThere(string tfm)
        {
            using var old = Compat.With570(tfm);
            var missing = new List<string>();
            foreach (var (name, where) in PublicTypes().Where(t => t.where != "removed"))
            {
                var before = old.LoadFromAssemblyName(new AssemblyName("ReflectorNet")).GetType(name);
                if (before == null)
                    continue; // not on this framework
                var now = Members(Facade.GetType(name)!).ToHashSet();
                missing.AddRange(Members(before).Where(m => !now.Contains(m)).Select(m => name.Split('.').Last() + ": " + m));
            }
            var known = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "RemovedMembers-5.7.0.txt")).Where(l => l.Length > 0 && l[0] != '#').ToList();
            var difference = missing.Except(known).Select(m => "gone: " + m).Concat(known.Except(missing).Select(m => "not gone: " + m)).ToList();
            Assert.True(difference.Count == 0, string.Join("\n", difference));
        }

        static IEnumerable<string> Members(Type type) => type
            .GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m switch
            {
                MethodBase b => b.IsPublic || b.IsFamily || b.IsFamilyOrAssembly,
                FieldInfo f => f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly,
                _ => false, // properties and nested types: by their accessors, and in the list of types
            })
            .Select(m => m switch
            {
                MethodBase b => (b.IsStatic ? "static " : b.IsVirtual && !b.IsFinal ? "virtual " : "") + b + " (" + string.Join(", ", b.GetParameters().Select(p => p.Name + (p.HasDefaultValue ? "=" + p.RawDefaultValue : ""))) + ")",
                _ => m + (m is FieldInfo { IsLiteral: true } f ? " = " + f.GetRawConstantValue() : ""),
            });

        // ── an assembly compiled against 5.7.0 ─────────────────────────────────────────────

        static string Metadata(string key) => typeof(FacadeTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;
        static string CompatDirectory(string tfm) => Path.Combine(Metadata("CompatDirectory"), tfm);

        // The compat assembly. Of what it references, only the named assemblies come from its own folder (ReflectorNet 5.7.0,
        // McpPlugin 8.26.1); the rest is this test process's: this repo's ReflectorNet and the McpPlugin it forwards to.
        sealed class Compat : AssemblyLoadContext, IDisposable
        {
            readonly string _directory;
            readonly string[] _own;
            public Assembly Assembly { get; }
            public Compat(string tfm, params string[] own) : base(isCollectible: true)
            {
                _directory = CompatDirectory(tfm);
                _own = own;
                Assembly = LoadFromAssemblyPath(Path.Combine(_directory, "ReflectorNet.Compat.dll"));
            }
            protected override Assembly? Load(AssemblyName name) => _own.Contains(name.Name) ? LoadFromAssemblyPath(Path.Combine(_directory, name.Name + ".dll")) : null;
            public void Dispose() => Unload();

            public static Compat With570(string tfm) => new Compat(tfm, "ReflectorNet", "McpPlugin", "McpPlugin.Common");
            public static Compat WithFacade(string tfm) => new Compat(tfm);
        }

        static Type Class(Assembly compat, string name) => compat.GetType("com.IvanMurzak.ReflectorNet.Compat." + name)!;
        static MethodInfo[] Methods(Type type) => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

        static string Call(Assembly compat, string method)
        {
            var mainThread = MainThread.Instance; // a static that a case replaces
            try { return (string)Class(compat, "Moved").GetMethod(method)!.Invoke(null, null)!; }
            catch (TargetInvocationException ex) { return "!" + ex.InnerException; }
            finally { MainThread.Instance = mainThread; }
        }

        public static IEnumerable<object[]> Moved() =>
            from tfm in new[] { "netstandard2.1", "net8.0" }
            from method in MovedMethods(tfm)
            select new object[] { tfm, method };

        static IEnumerable<string> MovedMethods(string tfm)
        {
            using var context = Compat.WithFacade(tfm);
            return Methods(Class(context.Assembly, "Moved")).Where(m => m.ReturnType == typeof(string) && m.GetParameters().Length == 0).Select(m => m.Name).ToList();
        }

        [Theory]
        [MemberData(nameof(Moved))]
        public void CompiledAgainst570_GivesWhat570Gives(string tfm, string method)
        {
            using var old = Compat.With570(tfm);
            using var now = Compat.WithFacade(tfm);
            Assert.Equal(new Version(5, 7, 0, 0), old.Assembly.GetReferencedAssemblies().Single(a => a.Name == "ReflectorNet").Version);
            var expected = Call(old.Assembly, method);
            Assert.False(expected.StartsWith("!", StringComparison.Ordinal), expected);
            Assert.Equal(expected, Call(now.Assembly, method));
        }

        [Fact]
        public void TheOldReflectorNetWithTheNewMcpPlugin_FailsWhereTheirTypesMeet()
        {
            // The old ReflectorNet.dll left next to the new McpPlugin: two sets of the same types.
            using var mixed = new Compat("netstandard2.1", "ReflectorNet");
            Assert.StartsWith("!System.MissingMethodException: Method not found: 'com.IvanMurzak.McpPlugin", Call(mixed.Assembly, "Plugin"));
            // Where they do not meet nothing fails: two main threads.
            Assert.Equal("ran5True", Call(mixed.Assembly, "MainThread_"));
            Assert.StartsWith("!System.MissingMethodException: Method not found: 'Void com.IvanMurzak.McpPlugin.RunTool..ctor(com.IvanMurzak.ReflectorNet.Reflector", Call(mixed.Assembly, "RunTool_"));
        }

        public static IEnumerable<object[]> Removed() => new[]
        {
            // A type that is gone: TypeLoadException; a member that is gone: MissingMethodException. Both name it.
            ("NewMember", "TypeLoadException", "com.IvanMurzak.ReflectorNet.Model.SerializedMember"),
            ("Serialize", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.Serialize"),
            ("Deserialize", "TypeLoadException", "com.IvanMurzak.ReflectorNet.Model.SerializedMember"),
            ("Registry", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.get_Converters"),
            ("RegisterConverter", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.get_Converters"),
            ("NewConverter", "TypeLoadException", "com.IvanMurzak.ReflectorNet.Converter.GenericReflectionConverter`1"),
            ("MethodCall", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.MethodCall"),
            ("FindMethod", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.FindMethod"),
            ("AreEqual", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Reflector.AreEqual"),
            ("ErrorTexts", "TypeLoadException", "type 'Error' from assembly 'ReflectorNet"),
            ("TypeOfMember", "MissingMethodException", "com.IvanMurzak.ReflectorNet.Utils.TypeUtils.GetTypeWithNamePriority"),
            ("ReadMember", "MissingMethodException", "com.IvanMurzak.ReflectorNet.ExtensionsJsonElement.DeserializeValueSerializedMember"),
            ("Exceptions", "TypeLoadException", "com.IvanMurzak.ReflectorNet.DeserializationException"),
        }.Select(r => new object[] { r.Item1, r.Item2, r.Item3 });

        [Theory]
        [MemberData(nameof(Removed))]
        public void UsingTheObjectLayer_FailsWithTheNameOfWhatIsMissing(string method, string exception, string name)
        {
            foreach (var tfm in new[] { "netstandard2.1", "net8.0" })
            {
                using var now = Compat.WithFacade(tfm);
                Exception? thrown = null;
                try { Class(now.Assembly, "Removed").GetMethod(method)!.Invoke(null, null); }
                catch (Exception ex) { thrown = ex is TargetInvocationException ? ex.InnerException : ex; }
                Assert.True(thrown?.GetType().Name == exception && thrown.Message.Contains(name, StringComparison.Ordinal), $"{tfm}: {thrown?.GetType().Name}: {thrown?.Message}");
            }
        }

        [Fact]
        public void EveryRemovedMemberIsTested()
        {
            using var now = Compat.WithFacade("net8.0");
            Assert.Equal(Methods(Class(now.Assembly, "Removed")).Select(m => m.Name).OrderBy(n => n), Removed().Select(r => (string)r[0]).OrderBy(n => n));
        }
    }
}
