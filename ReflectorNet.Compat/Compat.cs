/*
 * ReflectorNet
 * Author: Ivan Murzak (https://github.com/IvanMurzak)
 * Copyright (c) 2025 Ivan Murzak
 * Licensed under the Apache License, Version 2.0. See LICENSE file in the project root for full license information.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using com.IvanMurzak.McpPlugin;
using com.IvanMurzak.McpPlugin.Common.Model;
using com.IvanMurzak.ReflectorNet.Json;
using com.IvanMurzak.ReflectorNet.Model;
using com.IvanMurzak.ReflectorNet.Utils;
using Microsoft.Extensions.Logging;

namespace com.IvanMurzak.ReflectorNet.Compat
{
    /// <summary>Each method uses one part of ReflectorNet 5.7.0 that moved; its text is what 5.7.0 itself gives.</summary>
    public static class Moved
    {
        public sealed class Point { public int X { get; set; } public string? Name; }

        [Description("the point")]
        public static string Move(Point point, int by = 2, DayOfWeek? day = null) => $"{point.X + by}/{point.Name}/{day}";
        public static async Task<int> Later(int value) { await Task.Yield(); return value * 2; }

        // What a tool runner derives from (MethodWrapper's constructors and virtual methods).
        sealed class Runner : MethodWrapper
        {
            public Runner(Reflector reflector, MethodInfo method) : base(reflector, null, method) { }
            protected override object? GetParameterValue(Reflector reflector, ParameterInfo parameter, IReadOnlyDictionary<string, object?>? named)
                => parameter.Name == "by" ? 10 : base.GetParameterValue(reflector, parameter, named);
            protected override JsonNode? CreateOutputSchema(Reflector reflector, MethodInfo method) => new JsonObject { [JsonSchema.Type] = JsonSchema.String };
        }

        // What an engine installs.
        sealed class Inline : MainThread
        {
            public override bool IsMainThread => true;
            public override Task RunAsync(Task task) => task;
            public override Task<T> RunAsync<T>(Task<T> task) => task;
            public override Task RunAsync(Action action) { action(); return Task.CompletedTask; }
            public override Task<T> RunAsync<T>(Func<T> func) => Task.FromResult(func());
        }

        // What an engine registers for its own types.
        public struct Money { public int Cents; }
        sealed class MoneyConverter : JsonSchemaConverter<Money>
        {
            public override JsonNode GetSchema() => new JsonObject { [JsonSchema.Type] = JsonSchema.Integer };
            public override JsonNode GetSchemaRef() => new JsonObject { [JsonSchema.Ref] = JsonSchema.RefValue + Id };
            public override Money Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => new Money { Cents = reader.GetInt32() };
            public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Cents);
        }

        static MethodInfo Method(string name) => typeof(Moved).GetMethod(name)!;
        static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
        static Dictionary<string, object?> Arguments() => new Dictionary<string, object?> { ["point"] = Json("{\"x\":\"1\",\"Name\":\"n\"}"), ["day"] = Json("\"Friday\"") };

        public static string MethodWrapper_() => (string)MethodWrapper.Create(new Reflector(), null, Method(nameof(Move))).InvokeDict(Arguments()).Result!;
        public static string MethodWrapper_Derived() { var r = new Runner(new Reflector(), Method(nameof(Move))); return (string)r.InvokeDict(Arguments()).Result! + r.OutputSchema!.ToJsonString() + r.Description; }
        public static string MethodWrapper_Task() => MethodWrapper.Create(new Reflector(), null, Method(nameof(Later))).Invoke(CancellationToken.None, 4).Result!.ToString()!;
        public static string MethodWrapper_Error() { try { MethodWrapper.Create(new Reflector(), null, Method(nameof(Later))).Invoke(Json("\"x\"")).Wait(); return "?"; } catch (AggregateException ex) { return ex.InnerException!.GetType().Name; } }
        public static string MainThread_() { MainThread.Instance = new Inline(); return MainThread.Instance.Run(() => "ran") + MainThread.Instance.RunAsync(() => 5).Result + MainThread.Instance.IsMainThread; }
        public static string ArgumentsSchema() => new Reflector().GetArgumentsSchema(Method(nameof(Move))).ToJsonString();
        public static string ReturnSchema() => new Reflector().GetReturnSchema(Method(nameof(Later)))!.ToJsonString();
        public static string GenerateSchema() => new Reflector().JsonSchema.GenerateSchema(new Reflector(), new (Type, string, string?, bool)[] { (typeof(int), JsonSchema.Result, "d", true) }).ToJsonString();
        public static string TypeSchema() => typeof(Point).GetSchema(new Reflector())!.ToJsonString() + typeof(Point).GetSchemaRef(new Reflector())!.ToJsonString();
        public static string Converter() { var r = new Reflector(); r.JsonSerializer.AddConverter(new MoneyConverter()); return r.GetSchema<Money>().ToJsonString() + r.JsonSerializer.Serialize(new Money { Cents = 3 }) + (r.JsonSerializer.GetJsonConverter(typeof(Money)) as IJsonSchemaConverter)!.Id; }
        public static string Json_() { var r = new Reflector(); return r.JsonSerializer.Deserialize<Point>("{\"x\":\"7\"}")!.X + r.JsonSerializer.Serialize(DayOfWeek.Friday) + new Point { X = 1 }.ToJsonElement(r).GetRawText().Length + r.JsonSerializerOptions.PropertyNameCaseInsensitive; }
        public static string ToJson_() => new[] { 1, 2 }.ToJson(new Reflector())!.Replace("\r", "").Replace("\n", "").Replace(" ", "") + ((JsonNode)new JsonObject { ["a"] = 1 }).ToJsonElement()!.Value.GetRawText();
        public static string JsonElement_() { JsonElement? e = Json("\"5\""); return e.Deserialize<int>(new Reflector()).ToString(); }
        public static string Instances() => $"{new Reflector().CreateInstance<Point>()!.X}{new Reflector().GetDefaultValue<int>()}{new Reflector().GetSerializableFields(typeof(Point))!.Single().Name}{new Reflector().GetSerializableProperties(typeof(Point))!.Single().Name}";
        public static string TypeUtils_() => typeof(Dictionary<string, List<int[]>>).GetTypeId() + typeof(Point).GetTypeShortName() + TypeUtils.GetType("System.Collections.Generic.List<System.Int32>") + TypeUtils.IsPrimitive(typeof(Guid)) + typeof(int?).GetSchemaTypeId() + TypeUtils.GetDescription(Method(nameof(Move)).GetParameters()[0]);
        public static string AssemblyUtils_() => AssemblyUtils.AllTypes.Contains(typeof(Point)) + "" + AssemblyUtils.GetAssemblyTypes(typeof(Point).Assembly).Contains(typeof(Point));
        public static string MethodUtils_() => MethodUtils.IsParameterNullable(Method(nameof(Move)).GetParameters()[2]) + "" + MethodUtils.IsReturnTypeNullable(Method(nameof(Move)));
        public static string MethodRef_() => new MethodRef(Method(nameof(Later))) + new MethodData(new Reflector(), Method(nameof(Later))).ReturnType;
        public static string MethodRefJson() { var r = new Reflector(); return r.JsonSerializer.Deserialize<MethodRef>(r.JsonSerializer.Serialize(new MethodRef(Method(nameof(Later)))))!.ToString(); }
        public static string Logs_() { var logs = new Logs(); logs.Error("bad", 1); logs.Success("good"); return logs.ToString().Replace("\r", "") + logs.First!.Value.Type + (int)LogType.Critical; }
        public static string Constants() => Consts.MimeType.TextJson + JsonSchema.Defs + Consts.Emoji.Done + (int)MimeType.TextPlain + StringUtils.Null + StringUtils.NA;
        public static string Strings() => ((string?)null).ValueOrNull() + StringUtils.GetPadding(2).Length + StringUtils.IsNullOrEmpty("");
        public static string Cancellation() { var source = new CancellationTokenSource(); source.Cancel(); try { new TaskCompletionSource<int>().Task.WithCancellation(source.Token).Wait(); return "?"; } catch (AggregateException ex) { return ex.InnerException!.GetType().Name; } }
        public static string Cache() { var cache = new LruCache<string, int>(1); cache.GetOrAdd("a", _ => 1); cache.GetOrAdd("b", _ => 2); return cache.Count + "" + cache.TryGetValue("a", out _); }
        public static string Loggers() { var logger = new StringBuilderLogger(); logger.LogInformation("hello"); return logger.ToString().Contains("hello").ToString(); }
        public static string Members() { TypeMemberUtils.ClearAllCaches(); return TypeMemberUtils.GetField(typeof(Point), BindingFlags.Public | BindingFlags.Instance, "Name")!.Name; }
        public static string Json_Attribute() => JsonStringOrObjectAttribute.Schema.ToJsonString();

        // A plugin: McpPlugin's own API has ReflectorNet types in its signatures.
        sealed class Module : IReflectorModule
        {
            public int Order => 1;
            public void Configure(IReflectorModuleContext ctx) => ctx.Reflector.JsonSerializer.AddConverter(new MoneyConverter());
        }

        [AiToolType]
        static class Tools
        {
            [AiTool("compat-tool")]
            public static Money Double(Money money, int times = 2) => new Money { Cents = money.Cents * times };
        }

        public static string Plugin()
        {
            var reflector = new Reflector();
            using var plugin = new McpPluginBuilder(new com.IvanMurzak.McpPlugin.Common.Version())
                .WithToolsFromAssembly(new[] { typeof(Moved).Assembly })
                .WithReflectorModulesFromAssembly(new[] { typeof(Moved).Assembly })
                .Build(reflector);
            var tools = plugin.McpManager.ToolManager!;
            var listed = tools.RunListTool(new RequestListTool()).Result.Value!.Single(t => t.Name == "compat-tool");
            var called = tools.RunCallTool(new RequestCallTool("r", "compat-tool", new Dictionary<string, JsonElement> { ["money"] = Json("21") })).Result.Value!;
            if (called.Status != com.IvanMurzak.McpPlugin.Common.Model.ResponseStatus.Success) throw new InvalidOperationException(called.GetMessage());
            return listed.InputSchema.GetRawText() + called.Status + called.Content.Single().Text + ReferenceEquals(plugin.McpManager.Reflector, reflector);
        }

        // Binary compatibility of what a tool runner is created with.
        public static string RunTool_() => new RunTool(new Reflector(), null, "n", Method(nameof(Move))).Run("r", Arguments().ToDictionary(a => a.Key, a => (JsonElement)a.Value!)).Result.Content.Single().Text!;

#if NET6_0_OR_GREATER
        public static string NewTypes() { var r = new Reflector(); return r.JsonSerializer.Serialize(new DateOnly(2024, 2, 3)) + r.JsonSerializer.Deserialize<Half>("\"1.5\"") + new HalfJsonConverter().CanConvert(typeof(Half)) + new TimeOnlyJsonConverter().CanConvert(typeof(TimeOnly)) + new DateOnlyJsonConverter().CanConvert(typeof(DateOnly)); }
#endif
    }

    /// <summary>The object layer, which is gone: what happens to a caller.</summary>
    public static class Removed
    {
        sealed class Converter : com.IvanMurzak.ReflectorNet.Converter.GenericReflectionConverter<Moved.Point> { }

        public static void NewMember() => new SerializedMember().ToString();
        public static void Serialize() => new Reflector().Serialize(1);
        public static void Deserialize() => new Reflector().Deserialize<string>(new SerializedMember());
        public static void Registry() => new Reflector().Converters.ToString();
        public static void RegisterConverter() => new Reflector().Converters.Add(new Converter());
        public static void NewConverter() => new Converter().ToString();
        public static void MethodCall() => new Reflector().MethodCall(new Reflector(), new MethodRef());
        public static void FindMethod() => new Reflector().FindMethod(new MethodRef());
        public static void AreEqual() => new Reflector().AreEqual(1, 2);
        public static void ErrorTexts() => Reflector.Error.DataTypeIsEmpty();
        public static void TypeOfMember() => TypeUtils.GetTypeWithNamePriority(null, typeof(int), out _);
        public static void ReadMember() { JsonElement? e = null; e.DeserializeValueSerializedMember<int>(new Reflector()); }
        public static void Exceptions() { try { new Reflector().CreateInstance(typeof(int)); } catch (DeserializationException) { } }
    }
}
