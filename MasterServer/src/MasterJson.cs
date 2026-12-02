using System.Text.Json.Serialization;

namespace CWMaster;

/// System.Text.Json source generation for the files this server writes (config.json, accounts.json): same format as the
/// reflection serializer (camelCase, indented), and it also works in a NativeAOT build (the Android build, README.md),
/// where reflection serialization is off or loses trimmed members
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Config))]
[JsonSerializable(typeof(List<Accounts.Account>))]
partial class MasterJson : JsonSerializerContext { }
