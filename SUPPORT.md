# Podpora a řešení problémů

Tento dokument shrnuje, kam se obrátit a jak připravit hlášení, které půjde skutečně vyřešit.

## Kde získat pomoc

- **Chyba v aplikaci:** [GitHub Issues](https://github.com/Gasbyn/GasbynOptimizer/issues/new/choose).
- **Komunita:** [Discord server Gasbyn](https://discord.gg/VC4xf9DQ7A).
- **Hlášení problémů na Discordu:** [otevřít kanál](https://discord.gg/HUwmbSTNGu).
- **Návrhy a podpora vývoje:** [Discord](https://discord.gg/N4TM66Ybgq).

Před založením nového hlášení vyhledej, zda už někdo stejný problém neřešil.

## Co uvést v hlášení

1. Verzi Gasbyn Optimizeru.
2. Verzi Windows a číslo sestavení (Nastavení → Systém → O systému).
3. Základní informace o počítači, pokud souvisejí s problémem.
4. Přesný postup, který problém vyvolá.
5. Co jsi očekával a co se skutečně stalo.
6. Přesný text chyby nebo screenshot bez osobních údajů.

## Kde najdeš logy

Aplikační soubory jsou ve složce:

`%LocalAppData%\GasbynOptimizer`

- `log.txt` obsahuje záznamy změn a chyb.
- `settings.json` obsahuje nastavení aplikace.
- `state.json` obsahuje uložené původní hodnoty podporovaných změn.

Log před odesláním projdi. Odstraň osobní cesty, názvy účtů, názvy zařízení nebo jiné údaje, které nechceš zveřejnit. Nikdy neposílej hesla, přístupové tokeny, soukromé klíče ani celé osobní exporty nastavení.

## Antivirové hlášení

Nejdřív ověř, že máš originální instalátor z oficiálního [GitHub Releases](https://github.com/Gasbyn/GasbynOptimizer/releases) a že souhlasí SHA-256. Upozornění antiviru automaticky neznamená falešný poplach. Další postup je v [dokumentaci k antivirovým hlášením](docs/antivirus.md).

## Odezva podpory

Projekt je komunitní a podpora je poskytována podle dostupných možností. Není zaručena konkrétní doba odpovědi ani oprava každého nahlášeného problému.
