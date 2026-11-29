using OrchardCore.Modules.Manifest;

[assembly: Module(
    Name = "StrataCore Analytics",
    Author = "Tamar Kilasonia",
    Website = "https://github.com/tamarkilasonia/StrataCore",
    Version = "1.0.0",
    Description = "Document and approval analytics for StrataCore.",
    Category = "StrataCore"
)]

[assembly: Feature(
    Id = "StrataCore.Analytics",
    Name = "StrataCore Analytics",
    Description = "Shows a dashboard of the documents and the approval workflows, and exposes it in the REST API.",
    Category = "StrataCore",
    Dependencies =
    [
        "StrataCore.Approvals",
        "StrataCore.Organization",
    ]
)]
