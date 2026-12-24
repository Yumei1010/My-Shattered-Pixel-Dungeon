using System.Text.Json;
using GFramework.Core.Abstractions.Localization;
using GFramework.Core.Localization;

namespace MyShatteredPixelDungeon.Tests.localization;

public sealed class LocalizationDataTests
{
    [Theory]
    [InlineData("eng")]
    [InlineData("zhs")]
    [InlineData("zht")]
    public void FrameworkLoader_PreservesEveryRawMessageAcrossLanguageSwitches(string language)
    {
        var root = FindLocalizationRoot();
        var manager = new LocalizationManager(new LocalizationConfig
        {
            LocalizationPath = root,
            DefaultLanguage = "eng",
            FallbackLanguage = "eng",
            EnableHotReload = false,
            ValidateOnLoad = false
        });
        manager.Initialize();
        Assert.Equal(language != "eng", manager.SetLocale(language));
        Assert.Equal(language, manager.CurrentLocale);

        var files = Directory.GetFiles(Path.Combine(root, language), "*.json");
        Assert.Equal(9, files.Length);
        foreach (var file in files)
        {
            var module = Path.GetFileNameWithoutExtension(file);
            Assert.Equal(language, manager.GetTable(module).Language);
            using var table = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var message in table.RootElement.EnumerateObject())
            {
                Assert.True(manager.TryGetText(module, message.Name, out var actual),
                    $"Message could not be loaded: {language}/{module}/{message.Name}");
                Assert.Equal(message.Value.GetString(), actual);
            }
        }
    }

    private static string FindLocalizationRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "resource", "localization");
            if (Directory.Exists(candidate))
                return candidate;
        }

        throw new DirectoryNotFoundException("Could not find resource/localization from the test output directory.");
    }
}
