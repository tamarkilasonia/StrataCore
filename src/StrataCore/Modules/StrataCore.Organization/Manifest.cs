using OrchardCore.Modules.Manifest;

[assembly: Module(
    Name = "StrataCore Organization",
    Author = "Tamar Kilasonia",
    Website = "https://github.com/tamarkilasonia/StrataCore",
    Version = "1.0.0",
    Description = "Departments and department-based access for StrataCore.",
    Category = "StrataCore"
)]

[assembly: Feature(
    Id = "StrataCore.Organization",
    Name = "StrataCore Organization",
    Description = "Manages the departments of the organization, their members and managers. Members see the confidential documents of their departments.",
    Category = "StrataCore",
    Dependencies =
    [
        "StrataCore.Documents",
    ]
)]
