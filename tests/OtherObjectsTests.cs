namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>X01 D59: images whose page names a different object go to the "other objects" for later sets.</summary>
public class OtherObjectsTests
{
    private static readonly string[] M42 = ["Great Orion Nebula", "M 42", "NGC 1976", "Orion Nebula", "M42", "Messier 42"];

    [Fact]
    public void A_page_that_names_only_other_objects_is_another_object() =>
        Assert.True(OtherObjects.IsOther(["N 83B", "NGC 1748"], M42));

    [Fact]
    public void A_page_that_also_names_our_object_is_not() =>
        Assert.False(OtherObjects.IsOther(["M 42", "M 43", "Trapezium"], M42));

    [Fact]
    public void A_page_without_names_is_not_listed() =>
        Assert.False(OtherObjects.IsOther([], M42));
}
