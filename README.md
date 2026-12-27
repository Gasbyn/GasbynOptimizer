![Gasbyn Optimizer](Logo.png)

# Gasbyn Optimizer

**Český open-source nástroj pro správu, údržbu a úpravu nastavení Windows 10 a Windows 11.**

Gasbyn Optimizer sdružuje systémové úpravy do přehledného rozhraní. U podporovaných změn si ukládá původní hodnoty, takže je můžeš vrátit. Doporučení přizpůsobuje zjištěnému hardwaru a funkcím, které jsou na počítači dostupné.

> **Důležité:** Optimalizace není zárukou vyššího FPS, nižšího pingu ani rychlejšího počítače. Výsledek závisí na konkrétním hardwaru, ovladačích, verzi Windows a používaných programech.

<p align="center">
  <a href="https://github.com/Gasbyn/GasbynOptimizer/releases/latest"><strong>⬇️ Stáhnout nejnovější verzi</strong></a>
  ·
  <a href="https://github.com/Gasbyn/GasbynOptimizer/stargazers"><strong>⭐ Podpořit projekt hvězdičkou</strong></a>
  ·
  <a href="https://discord.gg/VC4xf9DQ7A"><strong>Discord</strong></a>
</p>

<p align="center">
  <a href="https://github.com/Gasbyn/GasbynOptimizer/releases/latest"><img alt="Nejnovější vydání" src="https://img.shields.io/github/v/release/Gasbyn/GasbynOptimizer?display_name=tag"></a>
  <a href="https://github.com/Gasbyn/GasbynOptimizer/blob/main/LICENSE"><img alt="Licence GPL-3.0" src="https://img.shields.io/github/license/Gasbyn/GasbynOptimizer"></a>
  <a href="https://github.com/Gasbyn/GasbynOptimizer/stargazers"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/Gasbyn/GasbynOptimizer?style=social"></a>
  <a href="https://github.com/Gasbyn/GasbynOptimizer/actions/workflows/build.yml"><img alt="Build installer" src="https://github.com/Gasbyn/GasbynOptimizer/actions/workflows/build.yml/badge.svg?branch=main"></a>
</p>

---

## Rychlý přehled

| Informace | Hodnota |
|---|---|
| Operační systém | Windows 10 / Windows 11 |
| Architektura | 64bit (x64) |
| Oprávnění | Správce Windows |
| Rozhraní | Čeština, volitelně angličtina |
| Technologie | C# / .NET 10 / WPF |
| Licence | GNU GPL v3 |
| Aktualizace | GitHub Releases |

## Co Gasbyn Optimizer nabízí

### Systémové úpravy
- Přehledné přepínače pro jednotlivé úpravy Windows.
- Kategorie pro soukromí, aktualizace, síť, výkon a hry, systém, napájení, vzhled, služby a hardware.
- Vyhledávání a filtry podle stavu, doporučení, novinek a podpory.
- Popis účelu, podrobnosti a upozornění na omezení nebo rizika.
- Pokročilý režim pro zkušenější uživatele. U podporovaných položek umožňuje zobrazit náhled konkrétních změn před potvrzením.

### Doporučení podle počítače
- Při spuštění zjišťuje informace o systému, procesoru, grafice, základní desce, paměti, discích a vybraných nainstalovaných programech.
- Označuje nepodporované položky a doporučuje úpravy, které dávají smysl pro zjištěnou konfiguraci.
- U některých úprav rozlišuje stolní počítač a notebook.

### Záloha a vrácení změn
- Před první úpravou ukládá původní hodnoty podporovaných nastavení.
- Vypnutí úpravy se pokusí obnovit uložený původní stav.
- Umí vytvořit bod obnovení Windows, pokud je tato možnost zapnutá a systém ji dovolí.
- Obsahuje samokontrolu, která rozpozná některé změny provedené Windows nebo jiným programem.

### Údržba a aplikace
- Úklid dočasných souborů, vybraných mezipamětí a DNS cache.
- Čištění cache a starších logů podporovaných aplikací.
- Kontrola a instalace aktualizací aplikací přes Windows Package Manager (winget).
- Správa vybraných předinstalovaných aplikací.
- Správa programů spouštěných při startu Windows.
- Některé úklidové a odinstalační akce jsou nevratné – před potvrzením si vždy přečti jejich popis.

### Ovladače a hardware
- Vyhledávání vybraných ovladačů v Microsoft Update Catalog.
- U podporovaného hardwaru kontroluje také zdroje výrobců NVIDIA a GIGABYTE.
- Zobrazuje nainstalované a nalezené verze ovladačů.
- U vybraných balíčků ověřuje podpis výrobce před instalací. Dostupnost ovladačů závisí na zařízení a zdroji.

### Další možnosti
- Vlastní plány napájení pro stolní počítač a notebook.
- Vybrané profily a nastavení grafiky NVIDIA.
- Export a import nastavení.
- Tmavý a světlý vzhled.
- Čeština a angličtina.
- Automatická kontrola nových verzí aplikace.

---

## Stažení a instalace

1. Otevři stránku **[Nejnovější vydání (Releases)](https://github.com/Gasbyn/GasbynOptimizer/releases/latest)**.
2. V části **Assets** stáhni soubor `GasbynOptimizer-Setup-<verze>.exe`.
3. Spusť instalátor a potvrď systémové okno Řízení uživatelských účtů (UAC).
4. Po instalaci spusť Gasbyn Optimizer.

Používej pouze soubory zveřejněné v tomto repozitáři. Pokud si nejsi jistý původem souboru, nespouštěj ho.

### Kontrola staženého instalátoru

Každé vydání obsahuje také soubor `SHA256SUMS.txt`. Pomocí PowerShellu můžeš vypočítat hash staženého instalátoru:

```powershell
Get-FileHash .\GasbynOptimizer-Setup-*.exe -Algorithm SHA256
```

Výsledek porovnej s odpovídajícím řádkem v `SHA256SUMS.txt` u stejného vydání. Podrobnosti a omezení kontrolního součtu popisuje [dokumentace k antivirovým hlášením](docs/antivirus.md).

## Než začneš měnit Windows

Gasbyn Optimizer pracuje s citlivými částmi systému. Používej ho uvážlivě:

1. **Zálohuj důležité soubory.** Bod obnovení není náhradou zálohy osobních dat.
2. **Přečti si popis každé úpravy.** Nezapínej vše hromadně bez porozumění.
3. **Zkontroluj náhled změn**, pokud je pro danou položku dostupný.
4. **Experimentální a pokročilé položky používej jen tehdy, když víš, co dělají.** Některé mohou omezit zabezpečení nebo vypnout funkce Windows.
5. **Počítej s tím, že ne každá akce je vratná.** Odinstalace aplikací a mazání souborů nelze vždy vrátit tlačítkem v programu.
6. **Po některých změnách je nutný restart.** Řiď se upozorněním aplikace.

Uložení původních hodnot pomáhá vrátit podporované úpravy, ale nezaručuje úplnou obnovu každého systému. Výsledek může ovlivnit Windows Update, ovladače, zásahy jiných aplikací nebo změna systému mezi zapnutím a vrácením úpravy.

## Aktualizace aplikace

Při spuštění aplikace kontroluje veřejná vydání na GitHubu. Pokud najde novější instalační balíček, nabídne nebo provede aktualizaci podle mechanismu aplikace. Když není dostupné připojení, aplikace může pokračovat bez stažení nové verze.

Vydání se vytvářejí pomocí **GitHub Actions**. Push do větve `main` spouští sestavení a vytvoření nového vydání. Instalátor je sestavován pro Windows x64 jako samostatný balíček; součástí vydání je i soubor s kontrolním součtem SHA-256.

Historii jednotlivých verzí najdeš také v aplikaci v sekci **Update log** a na stránce [Releases](https://github.com/Gasbyn/GasbynOptimizer/releases).

## Soukromí a síťová komunikace

Většina analýzy počítače a doporučování probíhá lokálně. Některé funkce ale přistupují k internetu – například automatická aktualizace, vyhledávání ovladačů a aktualizace aplikací přes winget.

Konkrétní účely síťových požadavků, druhy údajů použité při vyhledávání ovladačů a místní ukládání dat popisuje [Zásady soukromí](docs/privacy.md).

## Podpora a hlášení problémů

- **Chyba v aplikaci:** [založit hlášení na GitHubu](https://github.com/Gasbyn/GasbynOptimizer/issues/new/choose).
- **Nápověda a komunita:** [Discord server](https://discord.gg/VC4xf9DQ7A).
- **Hlášení problémů na Discordu:** [otevřít kanál](https://discord.gg/HUwmbSTNGu).
- **Návrhy a podpora vývoje:** [Discord](https://discord.gg/N4TM66Ybgq).

Před odesláním logu nebo screenshotu odstraň osobní údaje, názvy účtů, soukromé cesty a další citlivé informace. Další informace jsou v souboru [SUPPORT.md](SUPPORT.md).

## Vývoj a sestavení ze zdrojového kódu

### Požadavky
- Windows 10 nebo Windows 11 x64.
- .NET 10 SDK.
- Inno Setup 6 (pouze pro sestavení instalačního balíčku).

### Sestavení aplikace

```powershell
dotnet restore GasbynOptimizer.csproj
dotnet build GasbynOptimizer.csproj --configuration Release
```

### Publikování samostatné aplikace

```powershell
dotnet publish GasbynOptimizer.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

### Sestavení instalátoru

Po instalaci Inno Setup 6 spusť z kořenové složky repozitáře:

```powershell
iscc /DAppVersion=2.0.0.250 installer\GasbynOptimizer.iss
```

Číslo verze v příkazu uprav podle sestavované verze. Přesný postup automatického sestavení je v [GitHub Actions workflow](.github/workflows/build.yml).

Pokyny pro příspěvky do projektu jsou v [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

Zdrojový kód projektu je zveřejněn pod licencí **GNU General Public License v3.0 (GPL-3.0)**. Před použitím, úpravou nebo distribucí si přečti celý soubor [LICENSE](LICENSE).

Názvy a ochranné známky společností Microsoft, NVIDIA, AMD, Intel, GIGABYTE a dalších patří jejich vlastníkům. Uvádíme je pouze pro identifikaci podporovaných systémů, zařízení a produktů.

---

## Podpoř další vývoj

Jestli ti Gasbyn Optimizer pomáhá, můžeš projektu zdarma dát ⭐ **Star na GitHubu**:

**[⭐ Přidat hvězdičku Gasbyn Optimizeru](https://github.com/Gasbyn/GasbynOptimizer/stargazers)**

Hvězdička se započítá až po přihlášení ke GitHubu a potvrzení tlačítka **Star**. Z aplikace ani bez účtu ji za uživatele udělit nelze.

Děkuju za používání, zpětnou vazbu a hlášení chyb.

**Gasbyn**
