namespace Partner.Domain.Accounts;

public sealed record MatchScoreWeights
{
    public int Version { get; init; } = 2;
    public int Base { get; init; } = 10;
    public int SharedCategory { get; init; } = 30;
    public int SharedLanguage { get; init; } = 15;
    public int SimilarWorkMode { get; init; } = 10;
    public int AvailabilityOverlap { get; init; } = 20;
    public int PreferredLevel { get; init; } = 15;

    public bool IsValid() => Version == 2 && Base is >= 0 and <= 100 &&
        SharedCategory >= 0 && SharedLanguage >= 0 && SimilarWorkMode >= 0 &&
        AvailabilityOverlap >= 0 && PreferredLevel >= 0 &&
        (long)Base + SharedCategory + SharedLanguage + SimilarWorkMode + AvailabilityOverlap + PreferredLevel <= 100;
}

public sealed record MatchScore(int Value, string[] Reasons);

public static class MatchScoring
{
    public static MatchScore Calculate(MatchScoreWeights weights, string[] myCategories, string[] otherCategories,
        string[] myLanguages, string[] otherLanguages, MatchWorkMode myMode, MatchWorkMode otherMode,
        bool availabilityOverlap = false, MatchLevel myLevel = MatchLevel.Unspecified,
        MatchLevel otherLevel = MatchLevel.Unspecified, DesiredLevel desired = DesiredLevel.Any)
    {
        if (!weights.IsValid()) throw new ArgumentException("Invalid matching weights.", nameof(weights));
        var categories = myCategories.Intersect(otherCategories, StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var languages = myLanguages.Intersect(otherLanguages, StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var sameMode = myMode != MatchWorkMode.Any && otherMode != MatchWorkMode.Any && myMode == otherMode;
        var levelFits = categories.Length > 0 && LevelFits(myLevel, otherLevel, desired);
        var reasons = new List<string>();
        if (categories.Length > 0) reasons.Add("shared-category:" + string.Join(",", categories));
        if (languages.Length > 0) reasons.Add("shared-language:" + string.Join(",", languages));
        if (sameMode) reasons.Add("similar-work-mode");
        if (availabilityOverlap) reasons.Add("availability-overlap");
        if (levelFits) reasons.Add("preferred-level");
        if (reasons.Count == 0) reasons.Add("cross-category");
        return new(weights.Base + (categories.Length > 0 ? weights.SharedCategory : 0) +
            (languages.Length > 0 ? weights.SharedLanguage : 0) + (sameMode ? weights.SimilarWorkMode : 0) +
            (availabilityOverlap ? weights.AvailabilityOverlap : 0) + (levelFits ? weights.PreferredLevel : 0), reasons.ToArray());
    }

    public static bool LevelFits(MatchLevel mine, MatchLevel other, DesiredLevel desired) =>
        mine != MatchLevel.Unspecified && other != MatchLevel.Unspecified && desired switch
        {
            DesiredLevel.Peer => other == mine,
            DesiredLevel.MoreExperienced => other > mine,
            DesiredLevel.LessExperienced => other < mine,
            _ => false
        };
}
