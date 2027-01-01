namespace GasbynOptimizer.Core;

public enum ChangeKind { Added, Changed, Removed }

/// <summary>Jedna změna: stručný titulek a podrobnější popis (zobrazí se v podrobném Update logu).</summary>
public sealed record ChangeItem(ChangeKind Kind, string Title, string Detail = "");

/// <summary>Vydání s datem a časem (místní čas ČR) a seznamem změn.</summary>
public sealed record ChangeEntry(string Version, DateTime Released, IReadOnlyList<ChangeItem> Items);

/// <summary>Seznam změn po verzích, nejnovější nahoře. Při každém vydání se sem přidá nový záznam.</summary>
public static class Changelog
{
    private static ChangeItem Add(string title, string detail = "") => new(ChangeKind.Added, title, detail);
    private static ChangeItem Chg(string title, string detail = "") => new(ChangeKind.Changed, title, detail);

    public static readonly IReadOnlyList<ChangeEntry> Entries = new List<ChangeEntry>
    {
        new("2.0.0.253", new DateTime(2027, 1, 1, 12, 0, 0), new[]
        {
            Chg("Opravené rozpoznání systémového disku", "Pevný disk se už nemá tvářit jako SSD. Typ se teď bere přímo z disku (otáčky, prodleva, TRIM, model) a v Nastavení jde opravit i ručně."),
            Chg("Mnohem přesnější údaje o počítači", "Windows, procesor, grafika a monitory, paměť po modulech, deska, čipset, BIOS, TPM, disky, síť a zvuk. Opravené je i zjišťování virtualizace a typu PC."),
            Add("Vrácení změn", "Nová položka v levém panelu: body obnovení s datem a tím, co se od té doby změnilo, přehled zapnutých optimalizací a resety internetu, vzhledu, Windows a aplikací."),
            Add("Oprava nepodporovaných optimalizací", "Když je vypnutý pokročilý režim a přesto máš zapnuté něco nepodporovaného, optimizer nabídne úpravu."),
            Chg("Kratší levý panel", "Disk a systém jsou spolu, Zabezpečení se jmenuje Pokročilé. Aktualizace ovladačů je dočasně schovaná.")
        }),
        new("2.0.0.252", new DateTime(2026, 12, 29, 16, 0, 0), new[]
        {
            Add("Podrobnější údaje o počítači", "Stránka Nastavení teď u desky zobrazí i revizi (pokud ji výrobce vyplnil), u paměti typ DDR a takt v MHz, u Secure Bootu a virtualizace (VT-x/AMD-V) jejich zapnutý nebo vypnutý stav."),
            Chg("Přesnější rozpoznání systémového disku", "Počítače, kde se dřív u pevného disku (HDD) ukazovalo „nezjištěno“, by teď měly dostat správný výsledek."),
            Add("Restartovat do BIOSu / UEFI", "Nové tlačítko ve stránce Nastavení u Tento počítač."),
            Add("Potvrzení, když přepnutí ovlivní i jiné optimalizace", "Některé optimalizace mají společné kroky (např. různá nastavení Windows Update). Když zapnutí nebo vypnutí jedné změní i stav druhé, objeví se okno se seznamem, co přesně se změní."),
            Chg("Náhled změn u částečně zapnuté optimalizace", "V pokročilém režimu s náhledem teď ukáže jen kroky, které ještě nejsou nastavené.")
        }),
        new("2.0.0.250", new DateTime(2026, 12, 24, 10, 0, 0), new[]
        {
            Add("Málo používané služby", "Nová pokročilá optimalizace: rodičovská kontrola, pracovní složky, jazykové balíčky, mobilní sítě, jas na stolním PC, aktualizátor GIGABYTE a AMD balíčky na ruční spuštění."),
            Add("Účet Microsoft a NVIDIA Display Container", "Dva nové pokročilé přepínače s potvrzením. Jsou rizikové, nejsou doporučené."),
            Chg("Tisk, telefony a sdílení v síti", "Přibyly další služby tisku, přenosných zařízení, telefonie a klientské části sdílení."),
            Chg("Windows Hello, Recall, Teredo, MIDI a služby NVIDIA", "Doplněné o související služby, takže není potřeba víc přepínačů.")
        }),
        new("2.0.0.249", new DateTime(2026, 12, 23, 13, 0, 0), new[]
        {
            Chg("Optimalizace přeskakují programy, které nemáš", "Priorita pro známé aplikace a priorita launcherů nastaví jen to, co na PC opravdu je. Když si program doinstaluješ, ukáže se optimalizace jako částečná a jde doplnit."),
            Add("Limit FPS pro další programy", "Voicemod, Elgato (Studio, Camera Hub, Wave Link, Stream Deck, 4K Capture Utility), Streamlabs, Signal, TeamSpeak, Notion, hudební aplikace a další. Celý seznam je vidět v pokročilém režimu."),
            Chg("OBS optimalizace najdou i OBS ze Steamu"),
            Chg("SysMain a Prefetch na pevném disku", "Část určená pro SSD se na počítači s HDD přeskočí.")
        }),
        new("2.0.0.248", new DateTime(2026, 12, 23, 12, 0, 0), new[]
        {
            Add("Limit FPS pro programy na pozadí (NVIDIA)", "Nová dlaždice v kartě Profil grafiky NVIDIA. OBS, prohlížeče a VLC mají 120 FPS, Visual Studio Code 90, Discord, Spotify, launchery a nástroje 60, Bongo Cat a Wallpaper Engine 45. Hry se nemění a vypnutím se vše vrátí."),
            Add("OBS Studio: spouštět jako správce", "OBS dostane přednost na grafické kartě, takže se stream a nahrávka méně sekají."),
            Add("OBS Studio: použít výkonnou grafickou kartu", "Hlavně pro notebooky a počítače se dvěma grafikami."),
            Chg("Opravena odinstalace aplikací s chybou „kód 0“", "Týkalo se hlavně Mobilních zařízení (Cross Device). Odinstalace je důkladnější, a když ji Windows přesto nedovolí, ukáže se skutečný důvod.")
        }),
        new("2.0.0.247", new DateTime(2026, 12, 22, 19, 50, 0), new[]
        {
            Add("Odinstalace: Xbox Game Bar, Mobilní zařízení, Rychlá pomoc", "Tři nové položky mezi předinstalovanými aplikacemi."),
            Add("Vypnutí Senzoru úložiště (Storage Sense)", "Windows přestane sám na pozadí mazat soubory."),
            Chg("Profil grafiky NVIDIA si pamatuje zvolenou úroveň", "Po dalším spuštění už neukazuje Základní, když máš zapnuté Moderated nebo Maximum. Stejně se pamatuje i Fortnite profil."),
            Chg("Nový vzhled přepínače Fortnite profilu", "Místo tlačítka ZAPNUTO/VYPNUTO je klikací dlaždice s přepínačem a stavem."),
            Chg("Sloučené duplicitní optimalizace", "Kamera, tisk a Game Bar mají místo dvou přepínačů jeden.")
        }),
        new("2.0.0.240", new DateTime(2026, 12, 21, 14, 0, 0), new[]
        {
            Add("Profil grafiky NVIDIA: Základní, Moderated, Maximum", "Přepínač nad seznamem optimalizací (jen s grafikou NVIDIA) nastaví ovladač jako NVIDIA Profile Inspector. Moderated: nižší zpoždění bez ztráty kvality. Maximum: nejvyšší výkon a nejnižší zpoždění. Základní vrátí původní hodnoty."),
            Add("Fortnite profil zapnout nebo vypnout", "Samostatné tlačítko pod přepínačem nastaví ovladač speciálně pro Fortnite (maximální výkon GPU, neomezená shader cache, nižší zpoždění).")
        }),
        new("2.0.0.242", new DateTime(2026, 12, 22, 9, 40, 0), new[]
        {
            Add("Profil grafiky NVIDIA je v seznamu optimalizací", "Karta se Základní, Moderated a Maximum a profilem Fortnite se posouvá spolu s ostatními optimalizacemi v kategorii Výkon a hry. Přepínač jde ovládat myší, tažením i šipkami."),
            Add("Ovládání klávesnicí", "Gasbyn Optimizer jde ovládat jako Windows: Tab a Shift+Tab procházejí prvky, šipky se pohybují mezi kategoriemi a optimalizacemi, Mezerník nebo Enter přepíná, Ctrl+F vyhledává. Aktivní prvek je zvýrazněný."),
            Add("Další aplikace: Steam, CurseForge a launchery", "Nespouštět se se systémem: CurseForge, Overwolf, Battle.net, GOG Galaxy, EA app, Ubisoft Connect, Riot Client, Wallpaper Engine, Logitech G HUB, iCUE, Razer Synapse, Telegram, Slack, Teams, Zoom a Skype. Navíc nižší priorita herních launcherů při hraní. V běžném režimu se ukážou jen u aplikací, které program najde.")
        }),
        new("2.0.0.239", new DateTime(2026, 12, 20, 22, 0, 0), new[]
        {
            Add("Chytrý štítek NOVÉ a UPRAVENO", "Štítek se ukáže jen u toho, co je nové nebo se změnilo od tvého posledního spuštění: optimalizace, nově nainstalované aplikace, nové nebo změněné položky spouštění, ovladače s novou verzí i nové funkce. U kategorií v levém panelu je číslo, kolik tam toho je. Štítek zmizí, jakmile optimalizaci použiješ, a po dalším spuštění už se neukazuje.")
        }),
        new("2.0.0.238", new DateTime(2026, 12, 19, 15, 30, 0), new[]
        {
            Add("Náhled změn před použitím", "V pokročilém režimu se před zapnutím nebo vypnutím optimalizace ukáže, co přesně se změní (klíče registru, služby, úlohy, příkazy) a můžeš to potvrdit. Jde vypnout přepínačem „Náhled změn“ nad seznamem.")
        }),
        new("2.0.0.233", new DateTime(2026, 12, 18, 15, 0, 0), new[]
        {
            Chg("Zakázat vypínání zařízení", "Opravena chyba „Windows nedovolilo změnit řízení spotřeby“: u zařízení, která změnu převezmou až po restartu (např. síťová karta), se už nehlásí chyba."),
            Chg("Kategorie", "Zakázat vypínání zařízení je v kategorii Systém a služby. Správné kategorie dostaly i Vzdálená pomoc (Zabezpečení), tiskárny, dotyk a pero, ASUS a MSI aplikace a Crash Defender (Systém a služby) a NVIDIA/Intel telemetrie (Soukromí)."),
        }),
        new("2.0.0.232", new DateTime(2026, 12, 18, 14, 0, 0), new[]
        {
            Chg("Chytrá optimalizace síťové karty", "Opravena chyba, kvůli které se část nastavení (Green Ethernet, EEE, Wake on pattern a další) vůbec neprovedla. Když ovladač změnu odmítne, aplikace to teď ohlásí místo hlášky o úspěchu."),
            Chg("Zakázat vypínání zařízení", "Aplikace teď správně pozná, že je optimalizace zapnutá, i když Windows u některých zařízení změnu nedovolí."),
        }),
        new("2.0.0.231", new DateTime(2026, 12, 17, 17, 0, 0), new[]
        {
            Chg("Ovladače", "Karta Windows Update je úplně pryč. Hledání, výsledky i instalace přes Windows Update probíhají jen v oknech Ano/Ne."),
        }),
        new("2.0.0.230", new DateTime(2026, 12, 17, 16, 0, 0), new[]
        {
            Chg("Ovladače", "Karta Windows Update se zobrazí jen když jsou nalezené ovladače k instalaci. Chyby a prázdné výsledky se ukážou v okně."),
            Chg("Priorita pro známé aplikace", "Zase jedna optimalizace, rozšířená o další hry. Optimalizace jen pro programy gamepadu byla odebrána."),
        }),
        new("2.0.0.229", new DateTime(2026, 12, 17, 15, 0, 0), new[]
        {
            Add("Chytrá optimalizace síťové karty", "Projde pokročilé vlastnosti tvé karty (kabel i Wi-Fi) a změní jen to, co pomůže: úsporné režimy, řízení toku, Large Send Offload, moderace přerušení a vyrovnávací paměť. Nahrazuje tři dřívější síťové optimalizace."),
            Chg("Zákaz vypínání zařízení", "Nová jednotná optimalizace odškrtne „Povolit počítači vypnout toto zařízení“ u sítě, USB, Bluetooth, myši, klávesnice a ovladačů."),
            Chg("TCP/UDP", "Optimalizace TCP/IP je rozšířená a přibyla Optimalizace UDP pro hry a hovory (experimentální)."),
            Chg("Priorita pro známé aplikace", "Rozšířená o další hry (GTA V, Rocket League, EA FC, Elden Ring, Apex, Call of Duty a další). Optimalizace jen pro programy gamepadu byla odebrána."),
            Chg("Ovladače", "Windows Update se u ovladačů hledá jen přes okno „Chcete zkusit najít ovladače přes Windows Update?“. Karta se zobrazí jen když jsou nalezené ovladače, chyby a prázdné výsledky se ukážou v okně."),
        }),
        new("2.0.0.228", new DateTime(2026, 12, 15, 17, 0, 0), new[]
        {
            Chg("Okna ve stylu Optimizeru", "Všechna dotazovací a informační okna (Ano/Ne, OK) mají vzhled Gasbyn Optimizeru a tlačítka v jazyce aplikace, včetně samokontroly."),
            Chg("Částečně zapnuté optimalizace", "Po kliknutí na částečně zapnutou optimalizaci se okno zeptá, jestli ji Zapnout celou, nebo Vypnout."),
            Chg("Ovladače", "Kategorie Windows Update se zobrazí až po souhlasu v okně „Chcete zkusit najít ovladače přes Windows Update?“. Hledání teď zahrnuje i oficiální stránku podpory základní desky Gigabyte (čipová sada, zvuk, síť, Wi-Fi, Bluetooth, grafika APU) a všechna další zařízení v katalogu Microsoftu."),
        }),
        new("2.0.0.227", new DateTime(2026, 12, 14, 18, 0, 0), new[]
        {
            Add("Oznámení a lišta", "Nové optimalizace: Vypnout oznámení (vyskakovací bubliny) a Vypnout tlačítko Zobrazit plochu na liště (Windows 11)."),
            Add("Chytrá virtuální paměť", "Nastaví velikost stránkovacího souboru podle tvé RAM a volného místa na disku (experimentální, vyžaduje restart)."),
            Chg("Vizuální efekty na výkon", "Optimalizace průhlednosti a animací teď nastaví efekty jako Možnosti výkonu ve Vlastnostech systému."),
            Chg("Ovladače", "Hledání nejdřív zkusí web výrobce (NVIDIA), potom katalog Microsoftu. Když nic nenajde, nabídne hledání přes Windows Update. Nainstalované ovladače ukazují, které jsou aktuální a které mají novější verzi."),
            Chg("Odinstalace Edge", "Opravena chyba 532: odinstalace zkusí tři postupy včetně dočasné změny regionu a ručního odstranění souborů."),
        }),
        new("2.0.0.226", new DateTime(2026, 12, 14, 12, 0, 0), new[]
        {
            Add("Zvuk", "Zvuk: nižší zpoždění a stabilní přehrávání (vyšší priorita zvukového systému) a Zvuk: nesnižovat hlasitost při hovorech."),
            Add("Gamepad", "Vyšší priorita pro programy herních ovladačů (DS4Windows, DualSenseX, reWASD, JoyToKey, x360ce, Xpadder). Klávesnice a myš se nemění."),
            Chg("Prohlížeče na jedno tlačítko", "Odstranění balastu a hlášení teď platí pro všechny prohlížeče najednou: Chrome, Chromium, Edge, Brave, Vivaldi a Firefox. Dřívější nastavení pro Chrome, Brave a Edge se automaticky převedou."),
            Chg("Optimalizace her v okně", "Přidána podpora proměnné obnovovací frekvence (G-Sync, FreeSync) pro hry v okně."),
            Add("Další aplikace k odinstalování", "Microsoft Store (úplné odinstalování, experimentální), Spotify ze Storu, Netflix, Prime Video, Disney+ a TikTok."),
            Chg("Kratší popisky", "Dlouhé popisky v Údržbě a Nastavení jsou kratší a přehlednější."),
        }),
        new("2.0.0.221", new DateTime(2026, 12, 13, 10, 30, 0), new[]
        {
            Add("Ovladače i bez Windows Update", "Aktualizátor ovladačů si Windows Update na dobu hledání nebo instalace dočasně zprovozní, i když ho máš vypnutý, a pak vše vrátí do původního stavu (i po havárii aplikace). U každého ovladače ukáže nainstalovanou a novou verzi, doporučené (grafika, síť) jsou nahoře."),
            Add("Přehled nainstalovaných ovladačů", "V Údržbě, Aktualizace, Drivery je seznam všech ovladačů s verzí a datem, staré (3 roky a víc) jsou označené, a odkazy na oficiální stránky NVIDIA, AMD a Intel pro nejnovější ovladač grafiky. Funguje úplně bez Windows Update."),
            Chg("Ostřejší vykreslení", "Aplikace podporuje DPI každého monitoru zvlášť a vykresluje text i čáry přesně na pixely, takže na vysokém rozlišení nejsou vidět rozmazané okraje."),
            Chg("Pamatuje si okno", "Optimizer si pamatuje polohu, velikost (i přichycení k půlce nebo čtvrtině obrazovky), monitor a jeho rozlišení. Po změně rozlišení nebo při prvním spuštění zvolí velikost podle obrazovky."),
            Chg("Stahování aktualizace Optimizeru", "Při stahování nové verze má aplikace dočasně vyšší prioritu, po stažení se vrací běžná."),
            Chg("Oprava aktualizace aplikací", "Seznam aktualizací z wingetu se někdy nepodařilo zpracovat (u sloupce Verze byla mezi názvy sloupců jen jedna mezera). Teď se čte spolehlivě."),
            Chg("Chrome a Edge: odstranit balast a hlášení", "Přesunuto z Údržby do optimalizací (Soukromí). V Údržbě, Předinstalované aplikace, zůstalo jen odinstalování. Podobně i vypnutí Edge a spouštění Spotify, Discordu, Steamu a Epicu je mezi optimalizacemi."),
            Chg("Kopírování textu", "V pokročilém režimu jde název a popis optimalizací vybrat myší a zkopírovat."),
            Chg("Přehlednější Nastavení", "Karty jsou seřazené podle četnosti použití, mají jednotné mezery a odkazy na Discord jsou jen v části Podmínky a podpora."),
            Chg("Nepodporované a nedostupné jen v pokročilém režimu", "Filtry Zobrazit nepodporované a Zobrazit nedostupné jsou jen v pokročilém režimu a po jeho zapnutí jsou zapnuté. Bez pokročilého režimu se takové optimalizace neukazují."),
            Chg("Zaškrtávací políčka", "Nový vzhled zaškrtávacích políček v celé aplikaci, ve stylu Optimizeru."),
            Chg("Čištění prohlížečů v Úklidu", "Kategorie Prohlížeče zmizela, Vyčistit prohlížeče (nedoporučeno) je v Úklidu."),
            Add("Nejnovější ovladače bez Windows Update", "V Aktualizaci, Drivery, je nová sekce Nejnovější ovladače: najde novější ovladače pro grafiku, síť, zvuk, Bluetooth a čipovou sadu podle ID zařízení v katalogu Microsoftu a funguje i s vypnutým Windows Update. Tlačítko Stáhnout ovladač stáhne s procenty, ověří podpis a nainstaluje, podle potřeby nabídne restart. Zdroj je vidět v pokročilém režimu. Odkazy na stránky výrobců jsou pryč."),
            Chg("Procenta při stahování", "Aktualizace aplikací ukazuje procenta stahování a ovladače mají vlastní ukazatel."),
            Chg("Nový vzhled zaškrtávacích políček", "Jemnější rámeček, oranžový přechod se září a animovaná fajfka."),
        }),
        new("2.0.0.220", new DateTime(2026, 11, 30, 23, 50, 0), new[]
        {
            Chg("Jen jedna akce najednou", "Dokud běží jedna akce (zapnutí optimalizace, odinstalace, úklid, import), další se nespustí a ukáže se hláška, ať počkáš. Zabrání to chybě 0, když se spustily dvě akce naráz."),
            Chg("Odinstalace předinstalovaných aplikací jsou v Údržbě", "Kategorie Předinstalované aplikace zmizela z optimalizací. Najdeš ji v Údržbě na záložce Předinstalované aplikace. V optimalizacích zůstaly jen skutečné optimalizace."),
            Chg("Zobrazení úloh a Alt+Tab", "Skrytí tlačítka Zobrazení úloh doplněné o odebrání karet Edge z Alt+Tab. Win+Tab jde vypnout jen částečně, Windows ho úplně odstranit neumí."),
        }),
        new("2.0.0.219", new DateTime(2026, 11, 26, 22, 55, 0), new[]
        {
            Add("Průzkumník: skrýt tlačítko Domů", "V levém panelu Průzkumníka zmizí položka Domů (Home) a Průzkumník se otevře na Tento počítač. Jen Windows 11."),
        }),
        new("2.0.0.218", new DateTime(2026, 11, 26, 22, 20, 0), new[]
        {
            Add("Síť: vypnout MLD/IGMP a ICMP přesměrování", "Nová experimentální optimalizace v Síti: vypne multicastové hlášení (IGMP/MLD) a přijímání ICMP přesměrování. Pokud kvůli ní přestane fungovat FiveM, jde kdykoli vypnout."),
        }),
        new("2.0.0.217", new DateTime(2026, 11, 26, 22, 30, 0), new[]
        {
            Add("Aktualizace aplikací jen ručně", "Nové optimalizace v kategorii Windows Update vypnou aktualizace na pozadí pro Chrome (Google Update), Brave, Firefox, Opera, Adobe a Dropbox. Zakážou i verzované služby (např. GoogleUpdaterService159.0.8140.0) a aplikace je po samokontrole sama znovu vypne, když se po aktualizaci objeví nová. Edge má stejné vypnutí doplněné o úlohy."),
            Add("Vysoká priorita pro známé aplikace", "Jedno tlačítko nastaví vysokou prioritu OBS Studiu, Streamlabs, Fortnite, Robloxu, Minecraftu, CS2 a Valorantu. Seznam je v popisku."),
            Add("Windows Update jen ručně", "Windows se přestane aktualizovat automaticky, aktualizace spustíš ručně."),
        }),
        new("2.0.0.214", new DateTime(2026, 11, 22, 16, 10, 0), new[]
        {
            Add("Automatické aktualizace za běhu", "Když je aplikace zapnutá, každou minutu se zkontroluje nová verze. Drobná verze (změní se jen poslední číslo) se nainstaluje sama na pozadí. U větší verze s novými funkcemi se ukáže okno Teď / Později, aplikace se přesune do popředí a problikává v liště. Při Později se aktualizuje sama při příštím spuštění."),
            Add("Aktualizátor ovladačů", "V Údržbě, Aktualizace, je přepínač Aplikace / Drivery. Drivery vyhledá a nainstaluje přes Windows Update, takže nabídne jen ovladače, které pro tvůj počítač zveřejnil výrobce. Před instalací se vytvoří bod obnovení. Když Windows Update v systému chybí, kategorie Drivery se nezobrazí."),
            Add("Wi-Fi optimalizace", "Vypnutí úsporného režimu Wi-Fi adaptéru (doporučeno), nepřipojování k doporučeným otevřeným sítím (doporučeno), vypnutí Wi-Fi při připojeném kabelu a vypnutí mobilního hotspotu a Wi-Fi Direct. Na počítači bez Wi-Fi jsou nepodporované."),
            Add("Kamera: zakázat aplikacím přístup", "Aplikace nedostanou přístup ke kameře, kamera zůstane v systému. Lehčí varianta pro ty, kdo kameru nepoužívají."),
            Add("Kamera: vypnout podporu kamer", "Úplné vypnutí podpory kamer ve Windows. Experimentální, kamera přestane fungovat ve všech programech (Discord, Zoom, OBS)."),
            Chg("Méně kategorií", "Kategorie Pokročilé, Debloat, Služby, Vzhled, Disk, Wi-Fi a Hraní a výkon nahradilo devět přehlednějších: Soukromí, Výkon a hry, Disk a úložiště, Síť a Wi-Fi, Windows Update, Vzhled a pohodlí, Systém a služby, Předinstalované aplikace a Zabezpečení a funkce Windows."),
            Chg("Spouštěné aplikace v Údržbě", "Spouštěné aplikace už nejsou v levém menu, najdeš je v Údržbě.")
        }),
        new("2.0.0.202", new DateTime(2026, 11, 18, 14, 40, 0), new[]
        {
            Chg("Aktualizované podmínky použití", "Podmínky jsou doplněné o odinstalaci aplikací, mazání starých instalačních souborů, kontrolu aktualizací přes winget a export nastavení. Všichni je musí potvrdit znovu."),
            Chg("Spolehlivější zobrazení podmínek", "Souhlas se pamatuje v nastavení i v registru. Po nové instalaci, odinstalaci nebo smazání nastavení se podmínky ukážou znovu.")
        }),
        new("2.0.0.201", new DateTime(2026, 11, 17, 11, 30, 0), new[]
        {
            Add("Disk: optimalizace podle typu disku", "Nová kategorie Disk. Má úpravy pro HDD, SSD a NVMe. Doporučené jsou jen tam, kde to dává smysl. Optimalizace pro jiný typ disku, než máš (například HDD na počítači s NVMe), jsou dostupné jen v pokročilém režimu."),
            Chg("Vypnutí Prefetch a Superfetch jen pro SSD", "Na pevném disku by systém zpomalil, proto je teď nepodporované a jde použít jen v pokročilém režimu."),
            Chg("Filtr „Zobrazit nepodporované“", "Nepodporované optimalizace jsou ve výchozím stavu skryté. Zapneš je přepínačem nad seznamem. Použít jdou jen s pokročilým režimem v Nastavení."),
            Chg("Úklid zbytků aplikací maže i staré instalátory", "Smaže instalační soubory (setup, installer) ve Stažených souborech starší než 4 dny. Instalátor Gasbyn Optimizeru se smaže hned."),
            Chg("Odinstalace ukazuje víc aplikací", "Přibyly aplikace z Microsoft Store (třeba Hodiny), instalace jen pro tvůj účet a programy, které mají odinstalaci jen přes Windows Installer. Spouštěné aplikace ukazují i naplánované úlohy při přihlášení a 32bitové záznamy."),
            Chg("Loga aplikací", "V Odinstalaci aplikací a v Aktualizaci aplikací se u každé aplikace ukáže její logo."),
            Chg("Oprava odinstalace Microsoft Edge", "Odinstalace mimo EU končila chybou 532. Teď povolí odinstalaci oficiálním přepínačem a po dobu odinstalace vytvoří atrapu, kterou instalátor Edge hledá. Chybová hláška už neukazuje celý skript.")
        }),
        new("2.0.0.155", new DateTime(2026, 11, 11, 10, 30, 0), new[]
        {
            Chg("Chytrý detektor je přímo v optimalizacích", "Zvláštní stránka zmizela. Optimalizace, které se hodí právě na tvůj počítač, teď mají štítek Doporučeno stejně jako ty ručně doporučené, a v Podrobněji je napsáno proč. Zapnout doporučené zapne i je."),
            Add("Doporučení odinstalovat nepoužívané programy", "V Údržbě, Odinstalace aplikací, mají programy, které jsi 31 dní a déle nespustil, štítek Doporučeno a jsou nahoře. Údaj je ze záznamu Windows o spuštěných programech, hry spuštěné přes launcher se nezapočítávají."),
            Chg("Debloat ukazuje jen odstranitelné aplikace", "Aplikace, které na počítači nejsou nebo nejdou odinstalovat, se ukážou jen v pokročilém režimu."),
            Chg("Oprava odinstalace „error 0“", "Další odinstalace se při běžící odinstalaci ignoruje. Výsledek se určuje podle toho, jestli aplikace opravdu zmizela ze seznamu, a hláška říká, co se stalo, místo holého kódu.")
        }),
        new("2.0.0.146", new DateTime(2026, 11, 9, 10, 10, 0), new[]
        {
            Chg("Výchozí jazyk je čeština", "Aplikace i instalátor se vždy spustí česky, bez ohledu na jazyk Windows. Angličtinu si vybereš v Nastavení nebo v průvodci instalací.")
        }),
        new("2.0.0.145", new DateTime(2026, 11, 9, 9, 55, 0), new[]
        {
            Add("Samokontrola při každém spuštění", "Aplikace po startu zkontroluje, jestli Windows nebo jiný program nevrátil optimalizace, které jsi zapnul(a). Když ano, nabídne jejich opětovné zapnutí. Jde vypnout nebo spustit ručně v Nastavení."),
            Add("Chytrý detektor", "Nová stránka, která podle tvého hardwaru (notebook nebo PC, SSD nebo HDD, paměť, grafika) a nainstalovaných programů doporučí optimalizace i s vysvětlením proč. Všechno se vyhodnocuje lokálně, nic se neodesílá."),
            Add("Správce spouštěných aplikací", "Nová stránka se seznamem programů, které se spouští s Windows. Jde je vypnout a zapnout stejným způsobem jako ve Správci úloh, nic se nemaže."),
            Add("Export a import nastavení", "V Nastavení si vybereš, kam se zapnuté optimalizace uloží do souboru, a odkud se zase načtou."),
            Add("Jazyk a vzhled", "Výchozí je čeština a tmavý vzhled. V Nastavení jde přepnout na angličtinu a světlý vzhled, jazyk jde vybrat i při instalaci. Texty u jednotlivých optimalizací zatím zůstávají česky."),
            Add("Odkazy na Discord", "V Nastavení jsou odkazy na hlášení problémů, hodnocení a podporu změn."),
            Chg("Méně falešných poplachů antiviru", "K vydání se přikládá soubor SHA256SUMS.txt s kontrolním součtem instalátoru. Postup, jak se podpisem kódu zbavit varování úplně, je v dokumentaci."),
            Chg("Označení NOVÉ", "U sloučených optimalizací z minulé verze štítek NOVÉ zmizel. V této verzi se žádná optimalizace nepřidává ani neupravuje.")
        }),
        new("2.0.0.112", new DateTime(2026, 11, 8, 22, 0, 0), new[]
        {
            Chg("Sjednocené duplicitní optimalizace", "Přepínače, které dělaly totéž, jsou teď jeden. Telemetrie (základní), reklamy a doporučení, webové hledání a Cortana, synchronizace mezi zařízeními, SysMain a Prefetch, úspora energie síťových karet, efekty a animace, vzdálená připojení, hloubková telemetrie a Edge. Všechny kroky zůstaly, jen jsou pohromadě."),
            Add("Podrobný popisek u každé optimalizace", "Pod každou optimalizací je odkaz „Podrobněji“: co přepínač dělá, proč ho chceš a na co si dát pozor, napsáno lidskou řečí."),
            Chg("Barevné štítky", "Doporučeno je zelené, Nové modré, Experimentální fialové a Nepodporované červené, ať se dají rozlišit na první pohled."),
            Chg("FPS tester je Performance Tester", "Přejmenováno, protože v testeru časem přibude i ping a další měření.")
        }),
        new("2.0.0.89", new DateTime(2026, 11, 8, 21, 10, 0), new[]
        {
            Chg("Méně falešných poplachů antiviru", "Aplikace už nespouští PowerShell s kódovaným příkazem a parametrem „-ExecutionPolicy Bypass“, podle kterého antiviry (např. AVG, hláška „IDP.HELU.PSE96 – Command line detection“) poznávají škodlivé skripty. Skripty se předávají čitelně přes standardní vstup a příkazový řádek je čistý."),
            Add("Nápověda k antiviru v Nastavení", "Nová karta s postupem, co dělat, když antivirus aplikaci zablokuje (výjimka, nahlášení falešného poplachu, Discord).")
        }),
        new("2.0.0.88", new DateTime(2026, 11, 8, 20, 50, 0), new[]
        {
            Chg("Vypnuto vrací výchozí nastavení Windows", "Když optimalizaci vypneš, nastaví se výchozí hodnota podle Windows (registr, typ spouštění služeb, plán napájení Vyvážený), ne jen uložená záloha. Výjimkou jsou služby a nastavení ovladačů výrobců (NVIDIA, ASUS, MSI, AMD, síťové karty), kde Windows žádný výchozí stav neurčují a vrací se původní hodnota."),
            Chg("Opravené výchozí hodnoty", "Plánování GPU s hardwarovým urychlením se při vypnutí vrací na výchozí volbu Windows, Vzdálená plocha a Vzdálená pomoc na výchozí hodnoty a služby Mapy, Windows Search, Update Orchestrator, Centrum zabezpečení, Edge Update a Hyper-V (vmms) na správný typ spouštění.")
        }),
        new("2.0.0.86", new DateTime(2026, 11, 4, 9, 0, 0), new[]
        {
            Add("Rozšířené čištění cache, TEMP a logů aplikací", "Stávající tlačítko v Údržbě čistí starší cache, dočasné soubory a diagnostické logy dalších podporovaných aplikací včetně CapCut, Streamer.bot, Macro Deck, Streamlabs Desktop, Process Lasso a VS Code. Cache se čistí až po 7 dnech, TEMP po 3 dnech, logy po 14 dnech a crash reporty po 30 dnech. Běžící aplikace se přeskočí; nastavení, účty, cookies, projekty, světy, hry, stažené soubory a zdrojová média zůstávají."),
            Chg("Metadata vydavatele v EXE a instalátoru", "Windows nyní u souboru zobrazuje výrobce Gasbyn, produkt Gasbyn Optimizer, popis Windows Optimization Tool, copyright a verzi sestavení. Metadata jsou ověřena během CI buildu. Nejde o kryptografický podpis a samo o sobě to neodstraní SmartScreen ani antivirová varování.")
        }),
        new("2.0.0.85", new DateTime(2026, 11, 1, 20, 40, 0), new[]
        {
            Chg("Spánek a hibernace jsou dvě samostatné optimalizace", "Spánek (Sleep) a hibernaci jde zapnout či vypnout každou zvlášť, třeba hibernaci vypnout a spánek nechat. Upraveny názvy a popisy, ať je jasné, že se neovlivňují.")
        }),
        new("2.0.0.84", new DateTime(2026, 11, 1, 17, 20, 0), new[]
        {
            Add("Update log po aktualizaci", "Při prvním spuštění po stažení a po každé aktualizaci se ukáže, co je nového: datum a čas vydání a co bylo přidáno, upraveno nebo odebráno. Ukazování jde v okně vypnout."),
            Add("Podrobný Update log v Nastavení", "Nová karta v Nastavení: přepínač podrobného výpisu (výchozí vypnuto) a tlačítko, které Update log otevře kdykoli."),
            Add("Vypnout režim spánku (Sleep)", "Nová optimalizace v kategorii Systém a napájení. Zakáže stavy spánku, časovač usnutí a skryje „Spánek“ v nabídce vypnutí. Hibernace zůstává samostatná optimalizace.")
        }),
        new("2.0.0.67", new DateTime(2026, 10, 28, 20, 19, 0), new[]
        {
            Add("Hloubkové čištění disku", "V Údržbě: úklid souborů Windows Update, starých balíčků ovladačů a nepoužívaných jazyků jako ve Vyčištění disku."),
            Add("Plynulé animace", "Karty optimalizací naběhnou při hledání, filtrování i přepnutí kategorie, přepínače se plynule posouvají a stránky se plynule objeví."),
            Chg("Mnohem chytřejší hledání", "Výsledky se řadí podle relevance, nevadí překlepy, diakritika ani koncovky, hledá se i v kategoriích, anglicky a podle příbuzných slov. Když nic nenajde, nabídne „Mysleli jste…?“."),
            Chg("Stavy Zapnuto / Vypnuto", "U tlačítkových optimalizací se místo „Aktivní plán“ píše Zapnuto a Vypnuto, u aplikací Odinstalováno a Nainstalováno."),
            Chg("Oprava načítací animace", "Točící se ikona a posuvný pruh už nejsou pozadu ani mimo střed."),
            Chg("Rozšířený úklid dočasných souborů", "Přibyly miniatury ikon a protokoly Windows Update.")
        }),
        new("2.0.0.27", new DateTime(2026, 10, 24, 13, 6, 0), new[]
        {
            Add("Částečné vypnutí funkcí tiskáren", "Vypne tisk přes web, stahování ovladačů a vzdálený přístup k tiskové frontě. Lokální tiskárna dál funguje."),
            Add("Vypnutí offline map", "Windows přestanou na pozadí stahovat a aktualizovat mapy."),
            Add("Vypnutí dotyku a pera", "Dotyková klávesnice, rukopis a Windows Ink (kreslení perem)."),
            Add("Odinstalace aplikací v Debloatu", "25 aplikací Windows s tlačítkem Odinstalovat; Copilot, Hodiny, Fotoaparát, Edge a další jsou označené jako doporučené."),
            Chg("Vypnutí polohy a polohových služeb", "Rozšířeno o poskytovatele polohy, skripty s polohou a přístup aplikací k poloze."),
            Chg("Úplné vypnutí tisku", "Přejmenováno a rozlišeno od částečného vypnutí funkcí tiskáren."),
            Chg("Virtualizace částečně a plně", "VBS (částečně) a hypervizor včetně všech služeb Hyper-V (plně)."),
            Chg("Chytřejší vyhledávání", "Hledání bez diakritiky a koncovek, anglické a příbuzné výrazy.")
        }),
        new("2.0.0.6", new DateTime(2026, 10, 21, 22, 41, 0), new[]
        {
            Add("Optimalizace grafiky", "11 nových optimalizací pro NVIDIA, AMD a obecné nastavení grafiky."),
            Chg("Celé číslo verze v aplikaci", "Aplikace ukazuje celou verzi, ne jen 2.0.")
        })
    };

    public static ChangeEntry? For(string version) => Entries.FirstOrDefault(e => e.Version == version);
}
