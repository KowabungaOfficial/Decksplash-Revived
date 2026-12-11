// Geometry checks for every custom map (spawns on the ground, landing zone on a surface, nothing rideable out of
// bounds, paint area inside the game's paint grid, paint mesh under 65k vertices): dotnet run
static class Program { static int Main() { return Validate.Run(); } }
