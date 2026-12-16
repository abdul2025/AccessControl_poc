namespace AccessControl.Application.Features.Locations;

/// <summary>
/// How a site is written outside the Locations pages: organization, city, site — e.g. "SANS / Jeddah / HQ". The site code
/// alone is not enough, because it is unique only inside its organization.
/// </summary>
public static class SitePath
{
    public static string Format(string organizationCode, string? cityName, string siteCode) =>
        string.Join(" / ", new[] { organizationCode, cityName, siteCode }.Where(part => !string.IsNullOrEmpty(part)));
}
