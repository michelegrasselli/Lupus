namespace Lupus.Core;

public enum FasePartita
{
    NotteIntro,
    Notte,
    Alba,
    Giorno,
    Voto,
    Ballottaggio,
    Esecuzione,
    Finita
}

public enum EsitoPartita
{
    Buoni,
    Lupi,
    Diavolo,
    Pareggio
}

public enum TipoLog
{
    Configurazione,
    Notte,
    Potere,
    Morte,
    Trasformazione,
    Voto,
    Vittoria,
    Info
}

public enum TipoPasso
{
    Capobranco,
    Azione
}

/// <summary>
/// Poteri che possono essere registrati durante la notte. I poteri "Imputato*"
/// sono copie usate dall'Imputato grazie al ruolo di chi lo ha puntato.
/// </summary>
public enum Potere
{
    Lupo,
    Guardiano,
    Annullatore,
    Becchino,
    Veggente,
    Puttana,
    Spia,
    Cacciatore,
    Gufo,
    ImputatoLupo,
    ImputatoGuardiano,
    ImputatoPuttana,
    ImputatoVeggente,
    ImputatoSpia,
    ImputatoCacciatore,
    ImputatoGufo,
    Copione,
    Copione2,

    /// <summary>
    /// Passo senza un potere reale (informativo o segnaposto di un morto).
    /// Non deve mai essere trattato come un passo del branco.
    /// </summary>
    Nessuno
}

public sealed class AzioneNotte
{
    public Potere Potere { get; set; }
    public string AttoreId { get; set; } = "";
    public string BersaglioId { get; set; } = "";

    /// <summary>
    /// Tutti i giocatori che hanno agito insieme (ruoli duplicati). Vuoto per
    /// le azioni dei salvataggi vecchi e per i poteri con un solo attore.
    /// </summary>
    public List<string> AttoriIds { get; set; } = new();

    public IReadOnlyList<string> ElencoAttori() =>
        AttoriIds.Count > 0
            ? AttoriIds
            : (AttoreId.Length > 0 ? new[] { AttoreId } : Array.Empty<string>());
}

public sealed class PassoNotte
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public TipoPasso Tipo { get; set; } = TipoPasso.Azione;
    public Potere Potere { get; set; }
    public string? AttoreId { get; set; }

    /// <summary>
    /// Attori che condividono lo stesso passo: con due Guardiani (o un
    /// Copione diventato Guardiano) si svegliano insieme e puntano un solo
    /// bersaglio, come fa il branco. Se la lista è vuota vale il solo
    /// <see cref="AttoreId"/> (compatibilità con i salvataggi vecchi).
    /// </summary>
    public List<string> AttoriIds { get; set; } = new();

    public IReadOnlyList<string> ElencoAttori() =>
        AttoriIds.Count > 0
            ? AttoriIds
            : (AttoreId is { Length: > 0 } id ? new[] { id } : Array.Empty<string>());

    public int Priorita { get; set; } = 1000;
    public string Titolo { get; set; } = "";
    public string Istruzione { get; set; } = "";
    public List<string> OpzioniIds { get; set; } = new();
    public bool RichiedeConferma { get; set; }
    public bool Completato { get; set; }
    public bool Saltato { get; set; }

    /// <summary>
    /// Passo segnaposto di un ruolo i cui attori sono tutti morti: il
    /// narratore lo chiama lo stesso e ne simula l'azione, così l'ordine
    /// delle chiamate non rivela quali ruoli sono caduti. Non va mostrato ai
    /// giocatori.
    /// </summary>
    public bool AttoreMorto { get; set; }

    /// <summary>
    /// Il ruolo è vivo ma stanotte non ha nulla da fare (Imputato senza poteri
    /// da replicare, Cacciatore a riposo, Becchino senza morti, Copione che ha
    /// già copiato). Viene chiamato lo stesso e il narratore ne simula
    /// l'azione: altrimenti solo i ruoli morti sarebbero chiamati ogni notte.
    /// </summary>
    public bool SenzaAzione { get; set; }

    /// <summary>Il testo per il telefono di chi non ha azioni stanotte.</summary>
    public string? NotaAttore { get; set; }

    /// <summary>
    /// Il ruolo chiamato da un passo simulato: un Copione già trasformato
    /// viene chiamato come Copione anche se il suo ruolo è cambiato.
    /// </summary>
    public Ruolo? RuoloChiamato { get; set; }

    /// <summary>Il narratore finge la chiamata: non c'è un bersaglio.</summary>
    public bool DaSimulare => AttoreMorto || SenzaAzione;

    /// <summary>
    /// Tutti gli attori del passo sono stati annullati: il ruolo viene
    /// chiamato, ma non può scegliere un bersaglio. Il passo si chiude con
    /// una semplice conferma.
    /// </summary>
    public bool Annullato { get; set; }

    public string? Risultato { get; set; }
}

public sealed class VoceLog
{
    public int Turno { get; set; }
    public FasePartita Fase { get; set; }
    public TipoLog Tipo { get; set; }
    public string Testo { get; set; } = "";
    public DateTime Ora { get; set; } = DateTime.Now;
}

public sealed class EventoNotte
{
    public string Testo { get; set; } = "";
    public bool Riservato { get; set; }

    public EventoNotte() { }

    public EventoNotte(string testo, bool riservato = false)
    {
        Testo = testo;
        Riservato = riservato;
    }
}

public sealed class RisultatoNotte
{
    public List<string> MortiIds { get; set; } = new();
    public List<string> TrasformatiIds { get; set; } = new();
    public List<EventoNotte> Eventi { get; set; } = new();

    public bool NessunMorto => MortiIds.Count == 0;

    public void Normalizza()
    {
        MortiIds ??= new();
        TrasformatiIds ??= new();
        Eventi ??= new();
    }
}

public sealed class EsitoPasso
{
    public bool Ok { get; init; }
    public string? Errore { get; init; }

    public static EsitoPasso Successo() => new() { Ok = true };
    public static EsitoPasso Fallito(string errore) => new() { Ok = false, Errore = errore };
}
