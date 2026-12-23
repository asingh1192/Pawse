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

    private static readonly string[] Cat = ["Prrrrrr!", "Belly rubs!", "Paws up!", "Purrfect!", "Right there!", "Happy whiskers!"];
    private static readonly string[] Panda = ["Crunch, crunch!", "Sweet sugar cane!", "One more bite!", "Snack break!", "Munch munch!", "Happy panda!"];

    public static string Next(Companion pet)
    {
        var lines = pet switch { Companion.Cat => Cat, Companion.Panda => Panda, _ => Messages };
        int index;
        do index = Random.Shared.Next(lines.Length); while (index == _previous);
        _previous = index;
        return lines[index];
    }
}
