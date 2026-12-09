using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWebApp.Shared;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Greeting))]
public sealed partial class SharedJsonContext : JsonSerializerContext;
