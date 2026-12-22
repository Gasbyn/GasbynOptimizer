using System.ComponentModel;
using System.Runtime.CompilerServices;
using GasbynOptimizer.Core;

namespace GasbynOptimizer.UI;

/// <summary>Řádek v seznamu optimalizací (model pro zobrazení).</summary>
public sealed class TweakItem : INotifyPropertyChanged
{
    private TweakState _state;
    private bool _isBusy;
    private bool _advanced;
    private string _status = "";
    private bool _statusIsError;

    public TweakItem(Tweak tweak, TweakState state, string? unsupportedReason, bool recommended, bool advanced)
    {
        Tweak = tweak;
        _state = state;
        UnsupportedReason = unsupportedReason;
        IsRecommended = recommended;
        _advanced = advanced;
        SearchDoc = new SearchIndex.Doc { Name = tweak.Name };
        SearchDoc.Add(tweak.Name, 10);
        SearchDoc.Add(tweak.Category, 7);
        SearchDoc.Add(tweak.Id.Replace('-', ' '), 6);
        SearchDoc.Add(tweak.Description, 3);
        SearchDoc.Add(tweak.Note, 2);
        if (recommended) SearchDoc.Add("doporučeno doporučené recommended", 6);
        SearchDoc.Add(tweak.Detail, 1);
        if (tweak.Experimental) SearchDoc.Add("experimentální experimental", 6);
    }

    /// <summary>Slova pro chytré hledání (název, kategorie, popis, poznámka, stavy).</summary>
    public SearchIndex.Doc SearchDoc { get; }

    /// <summary>Výsledek posledního hledání, podle něj se při hledání řadí seznam.</summary>
    public double SearchScore { get; set; }

    public Tweak Tweak { get; }

    public bool IsNvCard => Tweak.Id == "nvidia-profile";

    public string Name => Tweak.Name;
    public string Description => Tweak.Description;
    public string Category => Tweak.Category;
    public string Note => Tweak.Note;
    public string Detail => Tweak.Detail;
    public bool HasDetail => !string.IsNullOrEmpty(Tweak.Detail);

    private bool _detailOpen;
    public bool IsDetailOpen
    {
        get => _detailOpen;
        set { if (_detailOpen == value) return; _detailOpen = value; Raise(); Raise(nameof(DetailLinkText)); }
    }
    public string DetailLinkText => _detailOpen ? "Skrýt podrobnosti ▴" : "Podrobněji ▾";
    public bool HasNote => !string.IsNullOrEmpty(Tweak.Note);
    public bool IsExperimental => Tweak.Experimental;
    public bool IsApplyOnly => Tweak.ApplyOnly;
    public string ApplyText => IsOn ? (Tweak.DoneText ?? "Zapnuto") : (Tweak.ApplyOnly && Tweak.DoneText != null ? "Odinstalovat" : "Použít");
    private Badge _badge;

    /// <summary>Chytrý štítek: nové nebo upravené od posledního spuštění (viz NewTracker).</summary>
    public Badge Badge => _badge;
    public bool IsNew => _badge == Badge.New;
    public bool IsUpdated => _badge == Badge.Updated;
    public bool IsFresh => _badge != Badge.None;

    public void SetBadge(Badge value)
    {
        if (_badge == value) return;
        _badge = value;
        if (value != Badge.None) SearchDoc.Add("nové nový nová upravené upraveno new updated", 6);
        Raise(nameof(Badge));
        Raise(nameof(IsNew));
        Raise(nameof(IsUpdated));
        Raise(nameof(IsFresh));
    }

    /// <summary>Doporučeno pro tento počítač (podle hardwaru a Windows).</summary>
    public bool IsRecommended { get; }

    // --- podpora --------------------------------------------------------------------------------

    public string? UnsupportedReason { get; }
    public bool IsSupported => UnsupportedReason == null;
    public string UnsupportedText => IsSupported ? "" : "Nepodporováno: " + UnsupportedReason;

    /// <summary>Nepodporovaná a pokročilý režim je vypnutý: ztmavit, zámek, nejde zapnout.</summary>
    public bool ShowLock => !IsSupported && !_advanced;

    /// <summary>Nepodporovaná, ale pokročilý režim je zapnutý: jen štítek, jde zapnout po potvrzení.</summary>
    public bool ShowUnsupportedBadge => !IsSupported && _advanced;

    /// <summary>V pokročilém režimu jde text optimalizací vybrat myší a zkopírovat.</summary>
    public bool IsAdvancedMode => _advanced;

    public void SetAdvanced(bool value)
    {
        if (_advanced == value) return;
        _advanced = value;
        Raise(nameof(IsAdvancedMode));
        Raise(nameof(ShowLock));
        Raise(nameof(ShowUnsupportedBadge));
        Raise(nameof(CanToggle));
        Raise(nameof(StateText));
    }

    // --- stav -----------------------------------------------------------------------------------

    public TweakState State
    {
        get => _state;
        set
        {
            if (_state == value) return;
            _state = value;
            Raise();
            Raise(nameof(IsOn));
            Raise(nameof(IsPartial));
            Raise(nameof(IsAvailable));
            Raise(nameof(CanToggle));
            Raise(nameof(StateText));
            Raise(nameof(ApplyText));
            Raise(nameof(ShowUnavailable));
        }
    }

    public bool IsOn => State == TweakState.On;
    public bool IsPartial => State == TweakState.Partial;
    public bool IsAvailable => State != TweakState.NotApplicable;

    /// <summary>
    /// Zapnout nebo vrátit jde podporovanou optimalizaci. Nepodporovanou jen v pokročilém režimu.
    /// V pokročilém režimu jde kliknout i na nepodporovanou optimalizaci, která na tomto PC nemá co měnit
    /// (aplikace pak vysvětlí, že se nic nezměnilo).
    /// </summary>
    public bool CanToggle =>
        !IsBusy && !(IsApplyOnly && IsOn) &&
        (IsAvailable ? IsSupported || _advanced || IsOn || IsPartial : _advanced && !IsSupported);

    /// <summary>Na tomto PC chybí to, co optimalizace mění (služba, úloha, program výrobce).</summary>
    public bool ShowUnavailable => !IsAvailable;

    public string UnavailableText =>
        "Na tomto počítači není nainstalováno nic, co by tato optimalizace měnila (například služba nebo program výrobce), takže není co zapnout.";

    public const string NothingToChange =
        "Nic se nezměnilo: na tomto počítači není nainstalováno nic, co by tato optimalizace měnila (například služba nebo program výrobce).";

    public string StateText
    {
        get
        {
            if (ShowLock) return "🔒 Nepodporováno";
            if (IsApplyOnly)
            {
                if (Tweak.DoneText != null)
                    return State == TweakState.On ? Tweak.DoneText : State == TweakState.NotApplicable ? "Nedostupné" : Tweak.TodoText ?? "Vypnuto";
                return State == TweakState.On ? "Zapnuto" : State == TweakState.NotApplicable ? "Nedostupné" : "Vypnuto";
            }

            return State switch
            {
                TweakState.On => "Zapnuto",
                TweakState.Off => "Vypnuto",
                TweakState.Partial => "Částečně",
                _ => "Nedostupné"
            };
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value) return;
            _isBusy = value;
            Raise();
            Raise(nameof(CanToggle));
        }
    }

    public string Status
    {
        get => _status;
        private set
        {
            _status = value;
            Raise();
            Raise(nameof(HasStatus));
        }
    }

    public bool HasStatus => !string.IsNullOrEmpty(_status);

    public bool StatusIsError
    {
        get => _statusIsError;
        private set
        {
            _statusIsError = value;
            Raise();
        }
    }

    public void SetStatus(string text, bool isError)
    {
        StatusIsError = isError;
        Status = text;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
