using FluentAssertions;
using ForensIQ.Core.Security;

namespace ForensIQ.Tests.Security;

public sealed class UploadRulesTests
{
    [Theory]
    [InlineData(@"C:\dumps\memory.raw", "memory.raw")]
    [InlineData("../../etc/passwd.dmp", "passwd.dmp")]
    [InlineData("..\\hidden\\..\\dump.vmem", "dump.vmem")]
    [InlineData("normal.mem", "normal.mem")]
    public void SanitizeFileName_keeps_only_a_safe_display_name(string input, string expected)
    {
        UploadRules.SanitizeFileName(input).Should().Be(expected);
    }

    [Fact]
    public void SanitizeFileName_removes_control_and_bidi_characters()
    {
        var result = UploadRules.SanitizeFileName("ev\u202Eil.dmp");

        result.Should().Be("evil.dmp");
    }

    [Theory]
    [InlineData("memory.raw", true)]
    [InlineData("memory.RAW", true)]
    [InlineData("memory.exe", false)]
    [InlineData("memory", false)]
    [InlineData("", false)]
    public void HasAllowedExtension_checks_the_allow_list(string fileName, bool expected)
    {
        var allowed = new[] { ".raw", ".vmem", ".dmp", ".mem" };

        UploadRules.HasAllowedExtension(fileName, allowed).Should().Be(expected);
    }

    [Fact]
    public void NormalizeExtension_adds_the_leading_dot_and_lower_cases()
    {
        UploadRules.NormalizeExtension("DMP").Should().Be(".dmp");
        UploadRules.NormalizeExtension(".Raw").Should().Be(".raw");
        UploadRules.NormalizeExtension(null).Should().BeEmpty();
    }

    [Fact]
    public void Plausibility_check_uses_the_random_storage_name_and_a_positive_size()
    {
        UploadRules.IsPlausibleMemoryImage("a1b2.dmp", 1).Should().BeTrue();
        UploadRules.IsPlausibleMemoryImage("a1b2.dmp", 0).Should().BeFalse();
        UploadRules.IsPlausibleMemoryImage("a1b2.exe", 10).Should().BeFalse();
    }
}
