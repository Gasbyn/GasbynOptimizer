# Zásady soukromí

**Projekt:** Gasbyn Optimizer  
**Repozitář:** https://github.com/Gasbyn/GasbynOptimizer

Tento dokument popisuje práci s daty podle aktuálně kontrolovaného zdrojového kódu. Neznamená nezávislý bezpečnostní audit ani právní stanovisko. Síťové chování se může změnit s novou verzí aplikace.

## 1. Co se zpracovává přímo v počítači

Aplikace lokálně zjišťuje informace potřebné pro zobrazení stavu systému a doporučení. Patří sem například:

- verze a sestavení Windows;
- procesor, grafická karta, základní deska, paměť a disky;
- vybraná zařízení a jejich ovladače;
- vybrané nainstalované aplikace a programy spouštěné při startu.

Tyto informace se používají pro místní detekci kompatibility, doporučení a zobrazení stavu optimalizací.

## 2. Síťová komunikace

Následující funkce používají internet:

| Funkce | Cíl komunikace | Účel |
|---|---|---|
| Automatická aktualizace Optimizeru | GitHub Releases API a soubory vydání | Kontrola verze a stažení instalačního balíčku |
| Vyhledávání ovladačů NVIDIA | Oficiální rozhraní NVIDIA | Vyhledání ovladače podle modelu grafické karty a verze Windows |
| Vyhledávání ovladačů základní desky GIGABYTE | Oficiální stránky GIGABYTE | Vyhledání dostupných balíčků pro zjištěný model základní desky |
| Vyhledávání ovladačů | Microsoft Update Catalog | Vyhledání ovladačů podle vybraných identifikátorů zařízení |
| Aktualizace aplikací | Windows Package Manager (winget) a jeho nakonfigurované zdroje | Vyhledání, stažení a instalace aktualizací aplikací |

Při běžných internetových požadavcích mohou příslušné servery zpracovat standardní síťové údaje, například IP adresu a hlavičky HTTP.

### Údaje použité při hledání ovladačů

Při vyhledávání ovladačů se používají některé technické údaje o zařízení. Podle konkrétního výrobce nebo zdroje může jít například o:

- model grafické karty a verzi Windows při dotazu na NVIDIA;
- výrobce, model a revizi základní desky při procházení podpory GIGABYTE;
- vybrané hardwarové identifikátory zařízení (například PCI, HDAUDIO nebo USB) při vyhledávání v Microsoft Update Catalog.

Tyto údaje jsou součástí dotazu potřebného k nalezení kompatibilního ovladače. Nejde o přenos zálohy nastavení, historie používání aplikace ani osobních souborů.

### Aktualizace přes winget

Kontrola a instalace aktualizací aplikací používá Windows Package Manager. Ten komunikuje se zdroji, které má uživatel a Windows nakonfigurované. Stažení a instalace balíčku se řídí pravidly příslušného zdroje a jeho vydavatele.

## 3. Místní soubory

Aplikace ukládá provozní data do:

`%LocalAppData%\GasbynOptimizer`

Mezi hlavní soubory patří:

- `state.json` – uložené původní hodnoty podporovaných změn;
- `log.txt` – záznamy o změnách a chybách;
- `settings.json` – nastavení aplikace.

Export nastavení se ukládá do umístění, které vybere uživatel. Tyto soubory nejsou součástí běžného dotazu na GitHub, NVIDIA, GIGABYTE ani Microsoft Update Catalog.

## 4. Telemetrie a účty

V aktuálně kontrolovaném zdrojovém kódu nebyla nalezena funkce, která by odesílala protokoly aplikace, exportovaná nastavení nebo analytické události na vlastní server Gasbyn. Aplikace nepoužívá účet Gasbyn ani cloudovou synchronizaci nastavení.

To nevylučuje zpracování údajů třetími stranami při výše popsaných síťových požadavcích. Zdroje třetích stran mají vlastní zásady ochrany soukromí.

## 5. Důležité upřesnění

Text podmínek zobrazený v aplikaci obsahuje zjednodušené tvrzení, že aplikace neodesílá informace o počítači. To je pro všechny funkce příliš obecné: při ručním vyhledávání ovladačů se některé technické identifikátory a modely zařízení odesílají příslušným výrobcům nebo do Microsoft Update Catalog, jak je popsáno výše.

Tento dokument uvádí konkrétnější popis chování aktuálně kontrolovaného zdrojového kódu. Text podmínek přímo v aplikaci je potřeba sjednotit s tímto popisem v některé z dalších verzí programu.

## 6. Změny dokumentu

Při podstatné změně síťového chování nebo ukládání dat bude tento dokument aktualizován. Doporučujeme kontrolovat jeho verzi spolu s vydáním aplikace.
