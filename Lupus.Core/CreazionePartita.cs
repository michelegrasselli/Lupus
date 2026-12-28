namespace Lupus.Core;

public static class CreazionePartita
{
    /// <summary>
    /// Controlla che la configurazione sia giocabile. Restituisce una lista
    /// vuota se va tutto bene, altrimenti i messaggi da mostrare al narratore.
    /// </summary>
    public static List<string> Valida(
        int numeroGiocatori,
        IReadOnlyDictionary<Ruolo, int> composizione,
        IReadOnlyList<string> nomi)
    {
        var errori = new List<string>();

        if (numeroGiocatori < 4)
            errori.Add("Servono almeno 4 giocatori.");

        var totaleRuoli = composizione.Values.Sum();
        if (totaleRuoli != numeroGiocatori)
            errori.Add($"La composizione ha {totaleRuoli} ruoli, ma i giocatori sono {numeroGiocatori}.");

        var lupi = composizione.GetValueOrDefault(Ruolo.Lupo);
        var altri = totaleRuoli - lupi;
        if (lupi == 0)
            errori.Add("Serve almeno un Lupo.");
        else if (lupi >= altri)
            errori.Add("I Lupi devono essere meno degli altri giocatori, altrimenti vincerebbero subito.");

        if (nomi.Count != numeroGiocatori)
            errori.Add($"Inserisci {numeroGiocatori} nomi (ne hai {nomi.Count}).");

        if (nomi.Any(string.IsNullOrWhiteSpace))
            errori.Add("Tutti i nomi devono essere compilati.");

        var duplicati = nomi
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .GroupBy(n => n.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicati.Count > 0)
            errori.Add($"Nomi duplicati: {string.Join(", ", duplicati)}.");

        return errori;
    }

    public static Partita Crea(
        IReadOnlyList<string> nomi,
        IReadOnlyDictionary<Ruolo, int> composizione,
        bool assegnaCasualmente = true)
    {
        var errori = Valida(nomi.Count, composizione, nomi);
        if (errori.Count > 0)
            throw new ArgumentException(string.Join(" ", errori));

        var ruoli = new List<Ruolo>();
        foreach (var info in Ruoli.Tutti)
        {
            var quantita = composizione.GetValueOrDefault(info.Ruolo);
            for (int i = 0; i < quantita; i++)
                ruoli.Add(info.Ruolo);
        }

        if (assegnaCasualmente)
            Mescola(ruoli);

        var partita = new Partita();
        for (int i = 0; i < nomi.Count; i++)
        {
            partita.Giocatori.Add(new Giocatore
            {
                Nome = nomi[i].Trim(),
                Ruolo = ruoli[i]
            });
        }

        // Il capobranco viene scelto a caso da Avvia, così non è sempre il
        // primo Lupo della lista (che dipende dall'ordine dei nomi).
        MotoreLupus.Avvia(partita);
        return partita;
    }

    /// <summary>
    /// Crea una partita da un elenco esplicito di giocatori con il proprio
    /// ruolo: il narratore decide chi è Lupo, chi è Veggente e così via.
    /// I ruoli non vengono mescolati e l'ordine dell'elenco non conta.
    /// </summary>
    public static Partita CreaDaRuoli(IReadOnlyList<(string Nome, Ruolo Ruolo)> giocatori)
    {
        var nomi = giocatori.Select(g => g.Nome).ToList();
        var composizione = giocatori
            .GroupBy(g => g.Ruolo)
            .ToDictionary(g => g.Key, g => g.Count());

        var errori = Valida(nomi.Count, composizione, nomi);
        if (errori.Count > 0)
            throw new ArgumentException(string.Join(" ", errori));

        var partita = new Partita();
        foreach (var (nome, ruolo) in giocatori)
        {
            partita.Giocatori.Add(new Giocatore
            {
                Nome = nome.Trim(),
                Ruolo = ruolo
            });
        }

        MotoreLupus.Avvia(partita);
        return partita;
    }

    /// <summary>
    /// Quanti giocatori avevano ogni ruolo all'inizio, prima che Copioni e
    /// Baby Lupo cambiassero: serve per rigiocare con gli stessi ruoli.
    /// </summary>
    public static Dictionary<Ruolo, int> ComposizioneIniziale(Partita partita) =>
        partita.Giocatori
            .GroupBy(g => g.RuoloIniziale ?? g.Ruolo)
            .ToDictionary(g => g.Key, g => g.Count());

    /// <summary>
    /// Ridistribuisce a caso i ruoli di una partita non ancora cominciata.
    /// Serve quando il narratore diventa l'AI: chi ha creato la stanza
    /// potrebbe aver già visto i ruoli e ora vuole giocare anche lui.
    /// </summary>
    public static void Rimescola(Partita partita)
    {
        var ruoli = partita.Giocatori.Select(g => g.Ruolo).ToList();
        Mescola(ruoli);

        for (int i = 0; i < ruoli.Count; i++)
            partita.Giocatori[i].Ruolo = ruoli[i];

        MotoreLupus.AssegnaCapobrancoCasuale(partita);
    }

    private static void Mescola<T>(IList<T> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = Random.Shared.Next(i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }
}
