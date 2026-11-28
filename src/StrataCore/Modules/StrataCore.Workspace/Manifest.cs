using OrchardCore.Modules.Manifest;

[assembly: Module(
    Name = "StrataCore Workspace",
    Author = "Tamar Kilasonia",
    Website = "https://github.com/tamarkilasonia/StrataCore",
    Version = "1.0.0",
    Description = "The core of StrataCore: permissions, user context, REST API conventions and the workspace shell.",
    Category = "StrataCore"
)]

[assembly: Feature(
    Id = "StrataCore.Workspace",
    Name = "StrataCore Workspace",
    Description = "Provides the StrataCore workspace, its permissions and its REST API conventions.",
    Category = "StrataCore",
    Dependencies =
    [
        "OrchardCore.Users",
        "OrchardCore.Roles",
        "OrchardCore.Navigation",
        "OrchardCore.Resources",
    ]
)]
