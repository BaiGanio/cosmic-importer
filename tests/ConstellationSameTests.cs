namespace BGAPI.Cosmic.Importer.Tests;

public class ConstellationSameTests
{
    [Theory]
    [InlineData("Bootes", "Boötes")]
    [InlineData("orion", "Orion")]
    [InlineData("Serpens Caput", "Serpens")]
    [InlineData("Serpens Cauda", "Serpens")]
    public void Same(string a, string b) => Assert.True(Constellations.Same(a, b));

    [Fact]
    public void Ursa_major_is_not_ursa_minor() => Assert.False(Constellations.Same("Ursa Major", "Ursa Minor"));
}
