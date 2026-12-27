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
