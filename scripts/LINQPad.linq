<Query Kind="Statements">
  <Reference Relative="..\app\Core\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Runtime.dll">D:\Projects\Sitecore\migration\app\Core\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Runtime.dll</Reference>
  <Reference Relative="..\app\Sdk\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Sdk.dll">D:\Projects\Sitecore\migration\app\Sdk\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Sdk.dll</Reference>
  <Reference Relative="..\app\Yaml\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Yaml.dll">D:\Projects\Sitecore\migration\app\Yaml\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Yaml.dll</Reference>
  <Namespace>Nevnet.Sitecore.Migration.Runtime</Namespace>
  <Namespace>Nevnet.Sitecore.Migration.Sdk</Namespace>
  <Namespace>Nevnet.Sitecore.Migration.Sdk.Instructions</Namespace>
  <Namespace>Nevnet.Sitecore.Migration.Yaml.V3</Namespace>
</Query>

var sourcePath = @"D:\Projects\MGIC\Migration\items";
var outputFolder = Path.Combine(
    Path.GetTempPath(),
    "Nevnet.Sitecore.Migration",
    "linqpad");

using var runtime = new MigrationRuntimeBuilder()
    .AddProvider(new YamlRepositoryProvider())
    .Build();

var report = await runtime.RunAsync(
    new MigrationJobOptions
    {
        MigrationName = "linqpad.content",
        OutputFolder = outputFolder,
        Repositories = new[]
        {
            RepositoryDefinition.Source("yaml", sourcePath)
        }
    },
    async (job, cancellationToken) =>
    {
        var source = job.Repositories.Get("source");
        var query = ItemQuery.Create()
            .Path("/sitecore/content/mgic/mgic")
            .Build();

        var results = source.ExecuteQuery(query);
        foreach (var current in results)
        {
            var fields = await current.GetFieldsAsync(
                cancellationToken: cancellationToken);

            job.Instructions.CreateItemWithFields(
                current.Item,
                fields.Project()
                    .Latest()
                    .NormalizeToLatest()
                    .Build());
        }
    });

report.Dump("Publication");
