# Ski-Center – informationssystem för en skidanläggning

Ett skrivbordssystem för personalen på en skidanläggning: kunder, bokning av boende, skiduthyrning, skidskola, betalningar och rapporter på ett ställe. Byggt som grupprojekt i kursen Systemutvecklingsprojekt på Högskolan i Borås, hösten 2026.

![Ski-Center](SkiCenterSystem/Image/ski-dashboard.png)

## Funktioner

- **Kunder:** privat- och företagskunder i ett gemensamt register, med kreditgräns och rabatt för företag
- **Bokning:** lediga boenden, samlingsbokningar (boende, utrustning och skidskola), ombokning, avbokning, in- och utcheckning
- **Skidshop:** reservation och utlämning av utrustning per exemplar, återlämning och status (till exempel trasig)
- **Skidskola:** kurser, privatlektioner, deltagarlistor och skidlärare
- **Ekonomi:** betalningsstatus, förfallna betalningar, fakturaunderlag och moms
- **Rapporter:** beläggning och försäljning som kan jämföras mellan perioder
- **Säkerhet:** inloggning med rollbaserad behörighet, hashade lösenord och loggning av ändringar
- **Förberett för AI:** gränssnitt för en framtida AI-tjänst som tolkar bokningsförfrågningar

## Teknik

C# · .NET 8 · WPF · Entity Framework Core 8 · SQL Server (LocalDB)

Koden är uppdelad i Models, Views, ViewModels, Services och Repositories.

## Kom igång

1. Installera Visual Studio 2022 med .NET 8 och SQL Server LocalDB.
2. Öppna `SkiCenterSystem.slnx`.
3. Skapa databasen i Package Manager Console:
   ```
   Update-Database
   ```
4. Starta projektet `SkiCenterSystem`.

Demokonton (lösenord `1234`): `reception1`, `skishop1`, `ekonomi1`, `chef1`, `admin1`. All kunddata i systemet är påhittad.

Bokningsbekräftelser via e-post kräver miljövariablerna `SKICENTER_SMTP_HOST`, `SKICENTER_SMTP_PORT`, `SKICENTER_SMTP_USER` och `SKICENTER_SMTP_PASSWORD`.

## Arbetssätt

Utvecklat i fyra Scrum-sprintar med en MoSCoW-prioriterad product backlog, user stories och acceptanskriterier. Totalt 115 testfall genomfördes, varav 101 godkända. Kända fel som återstår finns dokumenterade i projektrapporten.

## Gruppen

Grupp 14: Salam Farhat (projektledare, utveckling), Ayush Giri (kravansvarig), Mariam Dahir Adaow (utveckling), Ruba Al Masalma (test, dokumentation), Elias Bredberg (test), Nilob Jalal (design).
