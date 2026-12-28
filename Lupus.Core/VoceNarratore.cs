namespace Lupus.Core;

/// <summary>
/// Le frasi e i tempi del Narratore AI. Ogni frase nasce solo da
/// informazioni pubbliche: di notte dipende dal ruolo chiamato e da nient'altro
/// (mai da nomi, da quanti hanno quel ruolo o dal fatto che siano vivi), così
/// la voce non può tradire ciò che un narratore vero terrebbe per sé.
/// </summary>
public static class VoceNarratore
{
    // --- Tempi -----------------------------------------------------------

    /// <summary>
    /// Durata di un'azione simulata: 5 secondi, più o meno 2. Vale anche come
    /// durata minima delle chiamate vere, altrimenti un giocatore molto rapido
    /// farebbe riconoscere le chiamate finte.
    /// </summary>
    public static TimeSpan AttesaSimulata() => Caso(3, 7);

    /// <summary>Respiro tra un ruolo che si addormenta e il successivo.</summary>
    public static TimeSpan PausaTraRuoli() => Caso(1.5, 3);

    private static TimeSpan Caso(double minimo, double massimo) =>
        TimeSpan.FromSeconds(minimo + Random.Shared.NextDouble() * (massimo - minimo));

    // --- Notte -----------------------------------------------------------

    /// <summary>
    /// Il ruolo da chiamare per un passo. Si ricava dalla priorità, unica per
    /// ogni ruolo notturno, quindi è lo stesso per vivi, morti, annullati e
    /// Copioni già trasformati.
    /// </summary>
    public static Ruolo RuoloDaChiamare(PassoNotte passo) =>
        passo.Tipo == TipoPasso.Capobranco
            ? Ruolo.Lupo
            : Ruoli.Tutti.First(r => r.AzioneNotturna && r.Priorita == passo.Priorita).Ruolo;

    public static string Sveglia(Ruolo ruolo) => ruolo == Ruolo.Lupo
        ? $"Lupi, aprite gli occhi e riconoscetevi. {MotoreLupus.DomandaRuolo(ruolo)}"
        : $"{NomeParlato(ruolo)}, apri gli occhi. {MotoreLupus.DomandaRuolo(ruolo)}";

    public static string Addormenta(Ruolo ruolo) => ruolo == Ruolo.Lupo
        ? "Lupi, chiudete gli occhi."
        : $"{NomeParlato(ruolo)}, chiudi gli occhi.";

    public static string SollecitoNotte() => "La notte è ancora lunga. Chi è stato chiamato, faccia la sua scelta.";

    private static string NomeParlato(Ruolo ruolo) =>
        ruolo == Ruolo.Copione2 ? "Secondo Copione" : Ruoli.Nome(ruolo);

    // --- Fasi ------------------------------------------------------------

    public static string Benvenuto() =>
        "Benvenuti al villaggio. Io sarò il vostro narratore. "
        + "Guardate il vostro ruolo sul telefono, e non mostratelo a nessuno. "
        + "Quando vi chiamerò, aprite gli occhi, scegliete dal telefono in silenzio, e tornate a dormire.";

    public static string CalaLaNotte(int turno) => turno == 1
        ? "Il sole tramonta, e la prima notte scende sul bosco. Abbassate i telefoni, e chiudete tutti gli occhi."
        : Scegli(
            "Le ombre tornano ad allungarsi sul villaggio. È notte. Chiudete tutti gli occhi.",
            "Si spegne l'ultima candela, e il bosco ricomincia a sussurrare. È notte. Chiudete tutti gli occhi.",
            "La nebbia scende tra le case. È di nuovo notte. Chiudete tutti gli occhi.");

    public static string Risveglio() => Scegli(
        "Il gallo canta. Sorge il sole. Villaggio, apri gli occhi.",
        "La nebbia si dirada, e torna la luce. Villaggio, apri gli occhi.",
        "La notte è finita. Villaggio, apri gli occhi.");

    /// <summary>Solo gli eventi pubblici: quelli riservati non si leggono mai.</summary>
    public static string Alba(Partita p) => string.Join(" ",
        p.RisultatoNotte?.Eventi.Where(e => !e.Riservato).Select(e => e.Testo.Replace("...", "."))
        ?? Enumerable.Empty<string>());

    public static string? Gufo(Partita p)
    {
        var nomi = p.BallottaggioIds.Where(id => p.Giocatore(id)?.Vivo == true).Select(p.NomeDi).ToList();
        return nomi.Count == 0 ? null : $"Il Gufo ha cantato: oggi andrà al ballottaggio {Elenco(nomi)}.";
    }

    public static string ApriDibattito(int secondi) =>
        $"Villaggio, è il momento di parlare. Avete {Durata(secondi)} per discutere, accusare e difendervi.";

    public static string UltimoMinuto() => "Manca un minuto alla fine del dibattito.";

    public static string ChiudiDibattito() => "Silenzio. Il tempo delle parole è finito. Ora si vota.";

    // --- Voto ------------------------------------------------------------

    public static string ApriVoto(bool orario) =>
        "Chi andrà al rogo? Voterete uno alla volta, dal telefono, "
        + $"in senso {(orario ? "orario" : "antiorario")}.";

    public static string ApriBallottaggio(IReadOnlyList<string> candidati, bool pareggio, bool orario) =>
        (pareggio
            ? $"Il villaggio è diviso. Si vota di nuovo, solo tra {Elenco(candidati)}"
            : $"Si va al ballottaggio, tra {Elenco(candidati)}")
        + $", in senso {(orario ? "orario" : "antiorario")}.";

    public static string TurnoDiVoto(string nome, bool primo) =>
        primo ? $"Comincia {nome}." : $"Tocca a {nome}.";

    public static string VotoDato(string votante, string votato) => $"{votante} ha votato {votato}.";

    public static string SollecitoVoto(string nome) => $"{nome}, il villaggio aspetta il tuo voto.";

    public static string VotoConcluso() => "Hanno votato tutti.";

    public static string Rogo(string? condannato) => condannato == null
        ? "Il villaggio non ha trovato un accordo. Oggi nessuno va al rogo."
        : $"Il villaggio ha deciso. {condannato} va al rogo.";

    // --- Fine ------------------------------------------------------------

    public static string Vittoria(Partita p)
    {
        var esito = p.Esito switch
        {
            EsitoPartita.Buoni => "Il villaggio è salvo. I buoni hanno vinto.",
            EsitoPartita.Lupi => "Il branco ha preso il villaggio. I lupi hanno vinto.",
            EsitoPartita.Diavolo => "Sbranato e poi votato: il Diavolo ha vinto.",
            _ => "Non è rimasto nessuno. La partita finisce in parità."
        };

        // A partita finita i ruoli sono pubblici su tutti i telefoni.
        var lupi = p.Giocatori.Where(g => g.Ruolo == Ruolo.Lupo).Select(g => g.Nome).ToList();
        var chi = lupi.Count switch
        {
            0 => "",
            1 => $" Il lupo era {lupi[0]}.",
            _ => $" I lupi erano {Elenco(lupi)}."
        };

        return esito + chi + " Grazie per aver giocato.";
    }

    // --- Utilità ---------------------------------------------------------

    private static string Durata(int secondi)
    {
        var minuti = secondi / 60;
        if (secondi % 60 != 0 || minuti == 0) return $"{secondi} secondi";
        return minuti == 1 ? "un minuto" : $"{minuti} minuti";
    }

    private static string Elenco(IReadOnlyList<string> nomi) => nomi.Count < 2
        ? string.Concat(nomi)
        : $"{string.Join(", ", nomi.Take(nomi.Count - 1))} e {nomi[^1]}";

    private static string Scegli(params string[] frasi) => frasi[Random.Shared.Next(frasi.Length)];
}
