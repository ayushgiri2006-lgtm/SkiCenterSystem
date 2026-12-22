using SkiCenterSystem.Database;

Console.WriteLine("SkiCenter Database Tool");
Console.WriteLine("Databaskopplingen till SkiCenterSystem fungerar.");

SkiCenterDbContextFactory factory =
    new SkiCenterDbContextFactory();

Console.WriteLine("DbContextFactory hittades korrekt.");