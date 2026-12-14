using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

public static class SchemaService
{
    public static SchemaDefinition Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "Schema file not found.",
                path);
        }

        var deserializer = new DeserializerBuilder()
            .WithDuplicateKeyChecking()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .Build();

        var content = File.ReadAllText(path);

        return deserializer.Deserialize<SchemaDefinition>(content)
            ?? throw new InvalidOperationException("Invalid YAML schema.");
    }
}
