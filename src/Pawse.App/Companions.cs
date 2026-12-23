using System.Windows;
using System.Windows.Media.Imaging;
using Pawse.Core;

namespace Pawse.App;

public enum Companion { Dog, Cat, Panda }

internal static class Companions
{
    // The illustrated sheets have uneven margins. Crop each pose to its own
    // silhouette so paws meet the lane and the warning mark stays visible.
    private static readonly Dictionary<DogState, (Int32Rect Cat, Int32Rect Panda)> Frames = new()
    {
        [DogState.Idle]    = (new(40,40,345,342),   new(63,60,325,290)),
        [DogState.Walk]    = (new(447,50,365,332),  new(457,60,345,290)),
        [DogState.Sit]     = (new(875,15,325,375),  new(890,35,276,325)),
        [DogState.Sleep]   = (new(40,535,340,255),  new(35,520,353,230)),
        [DogState.Warn]    = (new(457,410,315,405), new(500,395,270,414)),
        [DogState.Run]     = (new(830,480,424,264), new(840,470,399,255)),
        [DogState.Grabbed] = (new(470,835,275,414), new(503,823,232,400)),
    };

    private static readonly Dictionary<string, BitmapImage> Sheets = new();

    public static BitmapSource Sprite(Companion pet, DogState pose)
    {
        if (pet == Companion.Dog) return Load(pose.ToString().ToLowerInvariant());
        if (pet == Companion.Cat && pose == DogState.Slap) return Load("CatSlap");
        var file = pose is DogState.Happy or DogState.Slap ? $"{pet}Special" : pet.ToString();
        var frame = (pet, pose) switch
        {
            (Companion.Cat, DogState.Happy) => new Int32Rect(48, 165, 1460, 720),
            (Companion.Panda, DogState.Happy) => new Int32Rect(115, 216, 520, 625),
            (Companion.Panda, DogState.Slap) => new Int32Rect(878, 67, 875, 775),
            _ => pet == Companion.Cat ? Frames[pose].Cat : Frames[pose].Panda
        };
        var sprite = new CroppedBitmap(Load(file), frame);
        sprite.Freeze();
        return sprite;
    }

    private static BitmapImage Load(string file)
    {
        if (Sheets.TryGetValue(file, out var cached)) return cached;
        var image = new BitmapImage(new Uri($"pack://application:,,,/Assets/{file}.png"));
        image.Freeze();
        return Sheets[file] = image;
    }
}
