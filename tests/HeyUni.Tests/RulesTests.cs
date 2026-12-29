using HeyUni.Application;
using HeyUni.Domain;

namespace HeyUni.Tests;

public class RulesTests
{
    [Theory]
    [InlineData(-4, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(9, 2)]
    [InlineData(10, 3)]
    [InlineData(25, 4)]
    [InlineData(49, 4)]
    [InlineData(50, 5)]
    public void Level_changes_exactly_at_each_threshold(long energy, int level) => Assert.Equal(level, EmployeeLevel.From(energy));

    [Theory]
    [InlineData("  Ana.Perez@Uni ", "ana.perez@uni")]
    [InlineData("ab", null)]
    [InlineData("-ana", null)]
    [InlineData("ana\n", "ana")]
    [InlineData("ana maria", null)]
    [InlineData("añá", null)]
    [InlineData(null, null)]
    public void Login_is_normalized_or_discarded(string? input, string? expected) => Assert.Equal(expected, LoginIdentifier.Normalize(input));

    [Theory]
    [InlineData("uam", "20001234", "20001234@uam")]
    [InlineData("uni", "20001234", "20001234@uni")]
    [InlineData("unan-leon", " 00-12345-6 ", "00123456@unan-leon")]
    [InlineData("una", "2000-1234U", "20001234u@una")]
    [InlineData("uam", "Ana Perez", null)]
    [InlineData("uam", "123", null)]
    [InlineData("uam", "20001234@uni", null)]
    [InlineData("inventada", "20001234", null)]
    [InlineData(null, null, null)]
    public void Card_belongs_to_one_university_and_is_never_a_name(string? university, string? card, string? expected) =>
        Assert.Equal(expected, LoginIdentifier.FromCard(university, card));

    [Fact]
    public void Catalog_codes_are_unique_and_every_name_fits_in_the_profile()
    {
        Assert.Equal(AcademicCatalog.Universities.Length, AcademicCatalog.Universities.DistinctBy(item => item.Code).Count());
        var careers = AcademicCatalog.Careers.SelectMany(area => area.Careers).ToList();
        Assert.Equal(careers.Count, careers.Distinct().Count());
        Assert.All(AcademicCatalog.Universities, item => Assert.Equal($"12345678901234567890@{item.Code}", LoginIdentifier.Normalize($"12345678901234567890@{item.Code}")));
        Assert.All(careers.Concat(AcademicCatalog.Universities.Select(item => item.Name)), name => Assert.InRange(name.Length, 2, 120));
    }

    [Fact]
    public void Length_counts_characters_like_postgresql()
    {
        Assert.Equal("👩‍💻", BoundedText.Require(" 👩‍💻 ", 3, 3));
        Assert.Throws<HeyUniException>(() => BoundedText.Require("   ", 1, 10));
        Assert.Throws<HeyUniException>(() => BoundedText.Require("a\0b", 1, 10));
        Assert.Null(BoundedText.Optional("  ", 10));
    }

    [Theory]
    [InlineData("once letras", false)]
    [InlineData("doce letras!", true)]
    [InlineData("😀😀😀😀😀😀", false)]
    [InlineData(null, false)]
    public void Password_needs_twelve_characters(string? password, bool accepted) => Assert.Equal(accepted, PasswordPolicy.Accepts(password));

    [Fact]
    public void Password_has_a_maximum_length() => Assert.False(PasswordPolicy.Accepts(new string('a', 129)));

    [Fact]
    public void Secrets_are_unique_and_only_their_hash_is_comparable()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => Secret.RecoveryCode().Text).ToHashSet();
        Assert.Equal(200, codes.Count);
        Assert.All(codes, code => Assert.Matches("^([A-HJ-NP-Z2-9]{4}-){5}[A-HJ-NP-Z2-9]{4}$", code));
        var token = Secret.SessionToken();
        Assert.Equal(Secret.HashOf(token.Text), token.Hash);
    }
}
