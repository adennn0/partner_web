namespace Partner.Domain.Goals;

public sealed record GoalCategory(string Id, string? ParentId, string Tr, string En);

public static class GoalCategories
{
    public static IReadOnlyList<GoalCategory> All { get; } =
    [
        new("fitness", null, "Spor ve açık hava", "Fitness & outdoors"),
        new("fitness.running", "fitness", "Koşu", "Running"),
        new("fitness.walking", "fitness", "Yürüyüş", "Walking"),
        new("fitness.training", "fitness", "Antrenman", "Training"),
        new("learning", null, "Öğrenme", "Learning"),
        new("learning.study", "learning", "Ders çalışma", "Studying"),
        new("learning.skills", "learning", "Yeni beceriler", "New skills"),
        new("language", null, "Dil pratiği", "Language practice"),
        new("language.speaking", "language", "Konuşma", "Speaking"),
        new("reading", null, "Okuma ve yazma", "Reading & writing"),
        new("reading.books", "reading", "Kitap okuma", "Reading books"),
        new("reading.writing", "reading", "Yazma", "Writing"),
        new("creative", null, "Yaratıcı uğraşlar", "Creative activities"),
        new("creative.art", "creative", "Sanat ve tasarım", "Art & design"),
        new("creative.music", "creative", "Müzik", "Music"),
        new("career", null, "Kariyer ve projeler", "Career & projects"),
        new("career.projects", "career", "Proje geliştirme", "Project work"),
        new("wellbeing", null, "İyi yaşam", "Wellbeing"),
        new("wellbeing.mindfulness", "wellbeing", "Farkındalık", "Mindfulness"),
        new("social", null, "Sosyal etkinlikler", "Social activities")
    ];

    public static bool Contains(string id) => All.Any(category => category.Id == id);
}
