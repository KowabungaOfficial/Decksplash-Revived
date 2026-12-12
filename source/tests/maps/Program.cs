// Geometry checks for every custom map (spawns on the ground, landing zone on a surface, nothing rideable out of
// bounds, paint area inside the game's paint grid, paint mesh under 65k vertices): dotnet run
// (The Strip reads its packed layout from res/map_strip.bin.)
using System.IO;
using DeckSplashRevival.MapGen;
static class Program
{
    static int Main()
    {
        string res = Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "../../../../../res"));
        if (!Directory.Exists(res)) res = Path.GetFullPath("../../res");
        Designs.Resource = n => { string f = Path.Combine(res, n); return File.Exists(f) ? File.ReadAllBytes(f) : null; };
        return Validate.Run();
    }
}
