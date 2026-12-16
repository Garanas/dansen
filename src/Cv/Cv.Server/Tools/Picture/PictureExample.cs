namespace Cv.Server.Tools.Picture;

/// <summary>What the story shows without JavaScript: what js/tools/afbeelding-story.js makes of its own pictures, in
/// Chrome at quality 80, and one block of the photo at quality 30. Shares are of the longest bar.</summary>
internal static class PictureExample
{
    public const string PhotoPng = "489,6 kB";
    public const string PhotoJpg = "28,3 kB";
    public const string PhotoWebp = "16,3 kB";
    public const string DrawingPng = "17,2 kB";
    public const string DrawingJpg = "18,4 kB";
    public const string DrawingWebp = "8,4 kB";

    public const string Text = "In dit blokje blijven 11 van de 64 getallen over. De pixels wijken gemiddeld 4 af, op een schaal van 0 tot 255. In het hele plaatje is 91% van de getallen nul.";

    public static readonly int[] Before =
    [
        131, 130, 128, 132, 131, 130, 131, 131, 117, 118, 130, 132, 131, 133, 132, 132,
        69, 70, 74, 82, 95, 94, 112, 114, 105, 109, 107, 108, 105, 102, 100, 100,
        141, 141, 139, 136, 133, 131, 130, 128, 132, 128, 130, 131, 130, 133, 131, 132,
        173, 175, 175, 176, 174, 173, 171, 173, 187, 189, 192, 195, 197, 197, 191, 188,
    ];

    public static readonly int[] Kept =
    [
        2, -1, 0, 0, 0, 0, 0, 0, -9, -1, 0, 0, 0, 0, 0, 0,
        7, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0,
        1, 1, 0, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 0, 0,
        -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    public static readonly int[] After =
    [
        132, 131, 130, 128, 127, 125, 124, 123, 120, 122, 126, 132, 138, 143, 148, 150,
        65, 68, 73, 80, 87, 94, 100, 103, 102, 102, 103, 103, 104, 104, 105, 105,
        140, 139, 137, 134, 130, 128, 125, 124, 130, 130, 130, 130, 130, 130, 130, 130,
        171, 172, 173, 175, 176, 178, 179, 180, 193, 193, 192, 191, 191, 190, 189, 189,
    ];
}
