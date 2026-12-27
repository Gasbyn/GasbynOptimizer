# Jak přispět do Gasbyn Optimizeru

Děkujeme za zájem o Gasbyn Optimizer. Uvítáme kvalitní hlášení chyb, návrhy na zlepšení dokumentace i promyšlené změny zdrojového kódu.

## Než začneš

- Projdi si [README](README.md), zejména upozornění k systémovým změnám.
- Zkontroluj, zda už stejný problém nebo návrh není uvedený v [GitHub Issues](https://github.com/Gasbyn/GasbynOptimizer/issues).
- U větších změn nejprve založ issue a popiš důvod i navrhované řešení.

## Hlášení chyb

Použij formulář [Nahlásit chybu](https://github.com/Gasbyn/GasbynOptimizer/issues/new?template=bug_report.yml). Uveď:

- verzi Gasbyn Optimizeru a verzi/sestavení Windows;
- kroky, kterými lze problém zopakovat;
- očekávaný výsledek a skutečné chování;
- přesnou chybovou hlášku, pokud se zobrazila.

Před přiložením logu jej zkontroluj a odstraň osobní údaje, soukromé cesty nebo jiné citlivé informace.

## Návrhy funkcí

Použij [formulář pro návrh funkce](https://github.com/Gasbyn/GasbynOptimizer/issues/new?template=feature_request.yml). Vysvětli problém, který chceš vyřešit, a proč by navrhovaná změna pomohla.

## Pull requesty

1. Vytvoř vlastní větev z aktuální větve `main`.
2. Proveď jednu logicky související změnu.
3. Popiš důvod změny a její dopady.
4. Ověř, že projekt lze sestavit.
5. Přilož kroky ručního ověření, pokud změna ovlivňuje chování aplikace.
6. Otevři pull request a vyplň jeho popis.

### Technické požadavky

- Windows 10/11 x64.
- .NET 10 SDK.
- Inno Setup 6 pro sestavení instalátoru.

Základní kontrola sestavení:

```powershell
dotnet restore GasbynOptimizer.csproj
dotnet build GasbynOptimizer.csproj --configuration Release
```

Publikování aplikace:

```powershell
dotnet publish GasbynOptimizer.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Automatický GitHub Actions workflow sestavuje aplikaci a instalátor. V repozitáři nyní není samostatný automatický unit-test projekt, proto uveď i ruční ověřovací kroky.

## Zásady pro změny

- Udržuj uživatelské texty primárně v češtině; anglické výrazy používej tam, kde jde o zavedené technické názvy.
- Každou novou systémovou úpravu jasně popiš a uveď možné vedlejší účinky.
- Nevydávej experimentální nebo potenciálně rizikovou změnu za bezpečnou či univerzálně doporučenou.
- U vratných úprav zachovej správné ukládání původních hodnot a logiku obnovy.
- Nevkládej do repozitáře přístupové tokeny, hesla, soukromé klíče, uživatelská data ani osobní logy.
- Nepřidávej závislosti bez jasného důvodu a nevkládej cizí kód bez ověření licence.

## Licence

Příspěvky do zdrojového kódu se zveřejňují pod licencí projektu GNU GPL v3. Před odesláním změny si přečti soubor [LICENSE](LICENSE).
