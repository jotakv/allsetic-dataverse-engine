using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

public static class SchemaService
{
    public static SchemaDefinition Load(string path)
    {
        return LoadInternal(path, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    private static SchemaDefinition LoadInternal(string path, HashSet<string> visited)
    {
        var fullPath = Path.GetFullPath(path);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "Schema file not found.",
                fullPath);
        }

        if (!visited.Add(fullPath))
        {
            throw new SchemaException($"Circular schema import detected: {fullPath}");
        }

        var deserializer = new DeserializerBuilder()
            .WithDuplicateKeyChecking()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .Build();

        var content = File.ReadAllText(fullPath);

        var current = deserializer.Deserialize<SchemaDefinition>(content)
            ?? throw new InvalidOperationException("Invalid YAML schema.");

        var baseDir = Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory();
        ResolveSitemapXml(current, baseDir);

        if (current.Imports == null || current.Imports.Count == 0)
        {
            return current;
        }

        var merged = new SchemaDefinition
        {
            Version = current.Version,
            LanguageCode = current.LanguageCode,
            Solution = new SolutionDefinition
            {
                Id = current.Solution.Id,
                Name = current.Solution.Name,
                Publisher = current.Solution.Publisher,
                Prefix = current.Solution.Prefix
            }
        };

        foreach (var importRelPath in current.Imports)
        {
            if (string.IsNullOrWhiteSpace(importRelPath))
                continue;

            var importFullPath = Path.IsPathRooted(importRelPath)
                ? importRelPath
                : Path.Combine(baseDir, importRelPath);

            var imported = LoadInternal(importFullPath, visited);

            if (string.IsNullOrWhiteSpace(merged.Solution.Id)) merged.Solution.Id = imported.Solution.Id;
            if (string.IsNullOrWhiteSpace(merged.Solution.Name)) merged.Solution.Name = imported.Solution.Name;
            if (string.IsNullOrWhiteSpace(merged.Solution.Publisher)) merged.Solution.Publisher = imported.Solution.Publisher;
            if (string.IsNullOrWhiteSpace(merged.Solution.Prefix)) merged.Solution.Prefix = imported.Solution.Prefix;

            merged.Choices.AddRange(imported.Choices);
            merged.Tables.AddRange(imported.Tables);
            merged.Relationships.AddRange(imported.Relationships);
            merged.Keys.AddRange(imported.Keys);
            merged.Forms.AddRange(imported.Forms);
            merged.Views.AddRange(imported.Views);
            merged.SecurityRoles.AddRange(imported.SecurityRoles);
            merged.EnvironmentVariables.AddRange(imported.EnvironmentVariables);
            merged.ModelDrivenApps.AddRange(imported.ModelDrivenApps);
        }

        merged.Choices.AddRange(current.Choices);
        merged.Tables.AddRange(current.Tables);
        merged.Relationships.AddRange(current.Relationships);
        merged.Keys.AddRange(current.Keys);
        merged.Forms.AddRange(current.Forms);
        merged.Views.AddRange(current.Views);
        merged.SecurityRoles.AddRange(current.SecurityRoles);
        merged.EnvironmentVariables.AddRange(current.EnvironmentVariables);
        merged.ModelDrivenApps.AddRange(current.ModelDrivenApps);

        return merged;
    }

    // Paths are relative to the YAML file that declares them, so commands work from any directory.
    private static void ResolveSitemapXml(SchemaDefinition schema, string baseDir)
    {
        foreach (var app in schema.ModelDrivenApps)
        {
            if (string.IsNullOrWhiteSpace(app.SitemapXmlPath) || !string.IsNullOrWhiteSpace(app.SitemapXml))
                continue;

            var sitemapPath = Path.GetFullPath(Path.Combine(baseDir, app.SitemapXmlPath));
            if (!File.Exists(sitemapPath))
                throw new FileNotFoundException("Sitemap XML file not found.", sitemapPath);

            app.SitemapXml = File.ReadAllText(sitemapPath);
        }
    }
}
