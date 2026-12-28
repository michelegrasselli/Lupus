namespace Lupus.Web.Services;

/// <summary>Una frase che il dispositivo sul tavolo deve pronunciare.</summary>
public sealed record Battuta(int Id, string Testo, IReadOnlyList<Pezzo> Pezzi);

/// <summary>
/// Stato del Narratore AI di una stanza: cosa sta dicendo, chi ha chiamato e
/// quale dispositivo gli presta la voce. Esiste solo finché il narratore è
/// l'AI. Contiene soltanto informazioni che possono stare sullo schermo in
/// mezzo al tavolo.
/// </summary>
public sealed class RegiaNarratore
{
    /// <summary>Dopo quanto silenzio il dispositivo è considerato spento.</summary>
    private static readonly TimeSpan SogliaBattito = TimeSpan.FromSeconds(10);

    private readonly object _sync = new();
    private string? _dispositivoId;
    private DateTime _ultimoBattito;
    private Battuta? _battuta;
    private int _ultimaConclusa;
    private bool _inCorso;
    private bool _salta;

    // --- Battute ----------------------------------------------------------

    public Battuta? Battuta { get { lock (_sync) return _battuta; } }

    public bool StaParlando { get { lock (_sync) return _battuta != null && _battuta.Id > _ultimaConclusa; } }

    public int NuovaBattuta(string testo, IReadOnlyList<Pezzo> pezzi)
    {
        lock (_sync)
        {
            _battuta = new Battuta((_battuta?.Id ?? 0) + 1, testo, pezzi);
            return _battuta.Id;
        }
    }

    public void Conclusa(int battutaId)
    {
        lock (_sync) _ultimaConclusa = Math.Max(_ultimaConclusa, battutaId);
    }

    // --- Dispositivo che parla --------------------------------------------

    /// <summary>
    /// Un solo dispositivo parla: resta quello attuale finché dà segni di
    /// vita. <paramref name="prendi"/> sposta la voce su chi la chiede.
    /// </summary>
    public bool Battito(string dispositivoId, bool prendi = false)
    {
        lock (_sync)
        {
            if (!prendi && _dispositivoId != dispositivoId && Vivo) return false;
            _dispositivoId = dispositivoId;
            _ultimoBattito = DateTime.UtcNow;
            return true;
        }
    }

    public void Scollega(string dispositivoId)
    {
        lock (_sync)
        {
            if (_dispositivoId == dispositivoId) _dispositivoId = null;
        }
    }

    public bool VocePresente { get { lock (_sync) return Vivo; } }

    public bool HaLaVoce(string dispositivoId)
    {
        lock (_sync) return Vivo && _dispositivoId == dispositivoId;
    }

    private bool Vivo => _dispositivoId != null && DateTime.UtcNow - _ultimoBattito < SogliaBattito;

    // --- Conduzione -------------------------------------------------------

    /// <summary>
    /// Priorità del ruolo chiamato adesso: finché il narratore non lo chiama,
    /// nessun telefono può agire.
    /// </summary>
    public int? PrioritaChiamata { get; set; }

    /// <summary>Chi è stato invitato a votare: gli altri aspettano.</summary>
    public string? VotanteChiamatoId { get; set; }

    /// <summary>Secondi rimasti al dibattito; null fuori dal dibattito.</summary>
    public int? SecondiDibattito { get; set; }

    public bool InPausa { get; set; }

    /// <summary>L'attesa di un'azione si è fatta lunga: il tavolo può proseguire.</summary>
    public bool PuoProseguire { get; set; }

    /// <summary>Scelto già nella lobby, così l'audio è pronto all'avvio.</summary>
    public string Benvenuto { get; } = new Lupus.Core.VoceNarratore().Benvenuto();

    public bool Presentata { get; set; }
    public bool Terminata { get; set; }

    /// <summary>Senza pausa e con una voce sul tavolo il tempo scorre.</summary>
    public bool Sospesa => InPausa || !VocePresente;

    public void RichiediSalto() { lock (_sync) _salta = true; }

    public bool ConsumaSalto()
    {
        lock (_sync)
        {
            var salta = _salta;
            _salta = false;
            return salta;
        }
    }

    /// <summary>Vero una sola volta: ogni stanza ha un solo conduttore.</summary>
    public bool Inizia()
    {
        lock (_sync)
        {
            if (_inCorso || Terminata) return false;
            return _inCorso = true;
        }
    }

    public void Interrompi()
    {
        lock (_sync) _inCorso = false;
        PrioritaChiamata = null;
        VotanteChiamatoId = null;
        SecondiDibattito = null;
        PuoProseguire = false;
    }
}
