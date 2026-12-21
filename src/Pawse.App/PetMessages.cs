namespace Pawse.App;

internal static class PetMessages
{
    private static readonly string[] Messages =
    [
        "Best human ever!",
        "That made my tail wag!",
        "You're my favorite person!",
        "More pets, please!",
        "I love you, human!",
        "That feels so nice!",
        "You've made my day!",
        "I'm one lucky dog!",
    ];

    private static int _previous = -1;

    public static string Next()
    {
        int index = Random.Shared.Next(_previous < 0 ? Messages.Length : Messages.Length - 1);
        if (_previous >= 0 && index >= _previous) index++;
        _previous = index;
        return Messages[index];
    }
}
