using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWebApp.Shared;

/// <summary>
///     Source-generated JSON for every type the API and the web app exchange, so neither needs reflection: the API is compiled with
///     NativeAOT and the web app is trimmed. Add a <see cref="JsonSerializableAttribute" /> line for each new type.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Greeting))]
public sealed partial class SharedJsonContext : JsonSerializerContext;
