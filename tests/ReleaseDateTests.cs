namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>The release date of an image page, in the forms the sources write (seen on 2026-11-28).</summary>
public class ReleaseDateTests
{
    [Theory]
    [InlineData("27 July 2017, 12:00", "2017-07-27")]
    [InlineData("4 May 2005, 18:00", "2005-05-04")]
    [InlineData("Jan. 28, 2025, 3:57 p.m.", "2025-01-28")]
    [InlineData("June 5, 2024, 9:00 a.m.", "2024-06-05")]
    [InlineData("Sept. 9, 2021", "2021-09-09")]
    [InlineData("12 January 2009", "2009-01-12")]
    [InlineData("2015:10:30", "2015-10-30")]
    [InlineData("2015:10:30 00:00:00+00:00", "2015-10-30")]
    [InlineData("2013-10-30T13:16:26-07:00", "2013-10-30")]
    [InlineData("10/30/2015", "2015-10-30")]
    [InlineData("30/10/2015", "2015-10-30")]
    public void A_known_form_gives_the_date(string text, string date) => Assert.Equal(date, ReleaseDate.Parse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("3/4/2015")]
    [InlineData("31 February 2020")]
    [InlineData("soon")]
    public void An_unknown_or_unsure_form_is_null(string? text) => Assert.Null(ReleaseDate.Parse(text));
}
