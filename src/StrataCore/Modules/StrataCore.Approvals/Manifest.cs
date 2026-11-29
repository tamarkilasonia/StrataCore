using OrchardCore.Modules.Manifest;

[assembly: Module(
    Name = "StrataCore Approvals",
    Author = "Tamar Kilasonia",
    Website = "https://github.com/tamarkilasonia/StrataCore",
    Version = "1.0.0",
    Description = "Multi-stage approval workflows for StrataCore documents.",
    Category = "StrataCore"
)]

[assembly: Feature(
    Id = "StrataCore.Approvals",
    Name = "StrataCore Approvals",
    Description = "Routes documents through approval workflows whose stages are reviewed by roles, and publishes approved versions.",
    Category = "StrataCore",
    Dependencies =
    [
        "StrataCore.Documents",
    ]
)]
