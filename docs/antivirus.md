# Antivirová hlášení a ověření instalátoru

Gasbyn Optimizer upravuje systémová nastavení Windows a některé funkce vyžadují oprávnění správce. Takové chování může u bezpečnostních programů vyvolat přísnější kontrolu. **Samotné upozornění ale nelze automaticky označit za falešný poplach.**

## Stahuj pouze z oficiálního zdroje

1. Otevři [oficiální stránku Releases](https://github.com/Gasbyn/GasbynOptimizer/releases).
2. Vyber nejnovější vydání.
3. Stáhni instalační soubor `GasbynOptimizer-Setup-<verze>.exe` z jeho sekce **Assets**.
4. Stáhni také `SHA256SUMS.txt` ze stejného vydání.

Nestahuj instalátor z náhodných webů, úložišť souborů ani od neznámých uživatelů.

## Kontrola SHA-256

V PowerShellu spusť:

```powershell
Get-FileHash .\GasbynOptimizer-Setup-*.exe -Algorithm SHA256
```

Výsledný hash porovnej s řádkem pro stejný soubor v `SHA256SUMS.txt`.

Shoda potvrzuje, že stažený soubor odpovídá souboru, pro který byl zveřejněn daný kontrolní součet. **SHA-256 samo o sobě nepotvrzuje totožnost autora ani bezpečnost programu.** Pokud by někdo ovládal také zdrojový repozitář nebo vydání, mohl by změnit soubor i zveřejněný součet.

## Digitální podpis a SmartScreen

V aktuálním GitHub Actions workflow není nakonfigurované digitální podepisování instalačního souboru. Metadata v EXE (například název produktu a vydavatel „Gasbyn“) nejsou digitálním podpisem a sama o sobě neověřují totožnost vydavatele.

Proto se může zobrazit upozornění Windows nebo antiviru. Podrobnosti o aktuálním stavu podpisu najdeš v dokumentu [Digitální podpis – aktuální stav](code-signing.md).

## Co dělat při upozornění antiviru

- Neobcházej varování bez kontroly zdroje a souboru.
- Ověř, že instalátor pochází z oficiálního GitHub Releases a odpovídá kontrolnímu součtu.
- Pokud upozornění přetrvává, můžeš soubor nahlásit výrobci antiviru jako možný falešný poplach. O výsledku rozhoduje výrobce antiviru.
- Nepřidávej aplikaci automaticky do výjimek jen proto, že to doporučuje neznámý návod nebo uživatel.
- Pro pomoc použij [hlášení problémů](https://discord.gg/HUwmbSTNGu) nebo [GitHub Issues](https://github.com/Gasbyn/GasbynOptimizer/issues).

Při hlášení přilož název souboru, verzi aplikace, název antiviru a přesný text upozornění. Neodesílej soukromé soubory ani citlivé údaje.
