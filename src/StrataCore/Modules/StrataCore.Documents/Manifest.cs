using OrchardCore.Modules.Manifest;

[assembly: Module(
    Name = "StrataCore Documents",
    Author = "Tamar Kilasonia",
    Website = "https://github.com/tamarkilasonia/StrataCore",
    Version = "1.0.0",
    Description = "Enterprise document management for StrataCore.",
    Category = "StrataCore"
)]

[assembly: Feature(
    Id = "StrataCore.Documents",
    Name = "StrataCore Documents",
    Description = "Manages enterprise documents: classification, tags, sharing, search, REST API and workspace screens.",
    Category = "StrataCore",
    Dependencies =
    [
        "StrataCore.Workspace",
    ]
)]
