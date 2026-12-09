// Tìm thư mục gốc repo (chứa PetSpa.slnx) và thư mục chứa assembly đã build của các module.
internal static class RepositoryPaths
{
    public static string Root { get; } = FindRoot();
    public static string Source => Path.Combine(Root, "src");
    public static string AssemblyDirectory => AppContext.BaseDirectory;

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PetSpa.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException("PetSpa.slnx was not found above the test output directory.");
    }
}
