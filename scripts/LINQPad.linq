<Query Kind="Statements">
  <Reference Relative="..\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.Abstractions.dll">D:\Projects\Sitecore\migration\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.Abstractions.dll</Reference>
  <Reference Relative="..\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.Console.dll">D:\Projects\Sitecore\migration\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.Console.dll</Reference>
  <Reference Relative="..\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.dll">D:\Projects\Sitecore\migration\app\Migrate\Cli\bin\Debug\net481\Microsoft.Extensions.Logging.dll</Reference>
  <Reference Relative="..\app\Migrate\Runtime\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.dll">D:\Projects\Sitecore\migration\app\Migrate\Runtime\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.dll</Reference>
  <Reference Relative="..\app\Migrate\Sdk\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Sdk.dll">D:\Projects\Sitecore\migration\app\Migrate\Sdk\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Sdk.dll</Reference>
  <Reference Relative="..\app\Migrate\Yaml\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Yaml.dll">D:\Projects\Sitecore\migration\app\Migrate\Yaml\bin\Debug\netstandard2.0\Nevnet.Sitecore.Migration.Yaml.dll</Reference>
  <Namespace>Microsoft.Extensions.Logging</Namespace>
  <Namespace>Nevnet.Sitecore.Migration.Runtime</Namespace>
  <Namespace>Nevnet.Sitecore.Migration.Sdk.Instructions</Namespace>
  <AppConfig>
    <Content>
      <configuration>
        <startup>
          <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8.1" />
        </startup>
        <fieldNormalization>
          <pipeDelimitedFieldTypes>
            <add name="Checklist" />
            <add name="Multilist" />
            <add name="Multilist with Search" />
            <add name="Name Value List" />
            <add name="Tag Treelist" />
            <add name="Taglist" />
            <add name="Treelist" />
            <add name="TreelistEx" />
            <add name="Tree with Search" />
            <add name="Multiroot Treelist" />
            <add name="tree" />
            <add name="tree list" />
          </pipeDelimitedFieldTypes>
        </fieldNormalization>
        <seededFieldIds>
          <!-- __Base templates -->
          <add id="{12C33F3F-86C5-43A5-AEB4-5598CEC45116}" />
          <!-- Masters -->
          <add id="{1172F251-DAD4-4EFB-A329-0C63500E4F1E}" />
          <!-- Editors -->
          <add id="{A0CB3965-8884-4C7A-8815-B6B2E5CED162}" />
        </seededFieldIds>
      </configuration>
    </Content>
  </AppConfig>
</Query>

var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
var logger = loggerFactory.CreateLogger("Migration");
var runtime = new MigrationRuntime(logger);

var session = runtime.CreateSession(new MigrationSessionOptions {
	SourcePath = @"D:\Projects\Sitecore\migration\items"
});

await session.BuildSourceIndexAsync();

await session.GenerateInstructionsAsync(
	new MigrationGenerationOptions {
		OutputPath = @"D:\Projects\Sitecore\migration\items\linqpad.ndjson",
	},
	builder => {
		builder.Path("/sitecore/content/mgic/mgic")
			.RootAndDescendants()
			.CreateItem();
	});