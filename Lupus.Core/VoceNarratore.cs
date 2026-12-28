namespace Lupus.Core;

/// <summary>
/// Le frasi e i tempi del Narratore AI. Ogni frase nasce solo da
/// informazioni pubbliche: di notte dipende dal ruolo chiamato e da nient'altro
/// (mai da nomi, da quanti hanno quel ruolo o dal fatto che siano vivi), così
/// la voce non può tradire ciò che un narratore vero terrebbe per sé.
///
/// Un'istanza accompagna una partita: pesca le varianti come da un mazzo, così
/// una frase non torna finché le altre non sono state dette.
/// </summary>
public sealed class VoceNarratore
{
    private readonly Dictionary<string, List<int>> _mazzi = new();
    private readonly Dictionary<string, int> _ultime = new();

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

    /// <summary>Tutti i modi di svegliare un ruolo: dipendono solo dal ruolo.</summary>
    public static IReadOnlyList<string> ModiDiSvegliare(Ruolo ruolo)
    {
        var nome = NomeParlato(ruolo);
        return ruolo == Ruolo.Lupo
            ?
            [
                "Lupi, aprite gli occhi e riconoscetevi.",
                "Qualcosa si muove tra gli alberi. Lupi, aprite gli occhi.",
                "È l'ora della caccia. Lupi, svegliatevi, e guardatevi in faccia.",
                "Lupi, uscite dalla tana. Aprite gli occhi."
            ]
            :
            [
                $"{nome}, apri gli occhi.",
                $"{nome}, svegliati.",
                $"Adesso tocca a te, {nome}. Apri gli occhi.",
                $"{nome}, è il tuo momento. Apri gli occhi.",
                $"Una candela si accende nel buio. {nome}, apri gli occhi."
            ];
    }

    /// <summary>
    /// La domanda al ruolo. All'Imputato non si dice mai quale potere ha
    /// copiato: rivelerebbe chi lo ha puntato.
    /// </summary>
    public static IReadOnlyList<string> Domande(Ruolo ruolo) => ruolo switch
    {
        Ruolo.Lupo => ["Chi verrà mangiato stanotte?", "Chi sarà la vostra preda?", "Scegliete chi non vedrà l'alba."],
        Ruolo.Annullatore => ["A chi annullerai il potere stanotte?", "Quale potere vuoi spegnere stanotte?", "Chi vuoi rendere impotente?"],
        Ruolo.Cacciatore => ["Su chi piazzerai la trappola stanotte?", "Davanti a quale porta metterai la tua trappola?", "Dove nascondi la trappola, stanotte?"],
        Ruolo.Guardiano => ["Chi proteggerai stanotte?", "Davanti a quale porta farai la guardia?", "Chi vuoi tenere al sicuro stanotte?"],
        Ruolo.Gufo => ["Chi manderai al ballottaggio?", "Su quale tetto andrai a posarti stanotte?", "Per chi canterai stanotte?"],
        Ruolo.Becchino => ["Di quale morto vuoi sapere?", "Quale tomba vuoi interrogare stanotte?", "Quale dei morti ha qualcosa da dirti?"],
        Ruolo.Puttana => ["Con chi vuoi spassartela stanotte?", "A quale porta busserai stanotte?", "Con chi passerai la notte?"],
        Ruolo.Veggente => ["Di chi vuoi sapere stanotte?", "Di chi vuoi leggere il cuore?", "Su chi interroghi la tua sfera?"],
        Ruolo.Spia => ["Chi spierai stanotte?", "Quale casa terrai d'occhio?", "Chi vuoi seguire nell'ombra?"],
        Ruolo.Imputato => ["Quale potere copiato userai stanotte?", "Se qualcuno ti ha cercato, usa il suo potere.", "Che cosa hai imparato stanotte? Usalo adesso."],
        _ => ["Chi copierai stanotte?", "Di chi vuoi prendere il posto?", "Quale volto vuoi indossare?"]
    };

    public static IReadOnlyList<string> ModiDiAddormentare(Ruolo ruolo)
    {
        var nome = NomeParlato(ruolo);
        return ruolo == Ruolo.Lupo
            ?
            [
                "Lupi, chiudete gli occhi.",
                "Lupi, tornate nella tana, e chiudete gli occhi.",
                "Basta così. Lupi, chiudete gli occhi."
            ]
            :
            [
                $"{nome}, chiudi gli occhi.",
                $"{nome}, torna a dormire.",
                $"Va bene, {nome}. Chiudi gli occhi.",
                $"Riposa, {nome}. Chiudi gli occhi."
            ];
    }

    public string Sveglia(Ruolo ruolo) =>
        $"{Pesca($"sveglia{ruolo}", ModiDiSvegliare(ruolo))} {Pesca($"domanda{ruolo}", Domande(ruolo))}";

    public string Addormenta(Ruolo ruolo) => Pesca($"addormenta{ruolo}", ModiDiAddormentare(ruolo));

    public string SollecitoNotte() => Pesca("sollecitoNotte",
    [
        "La notte è ancora lunga. Chi è stato chiamato, faccia la sua scelta.",
        "Il bosco aspetta. Chi è sveglio, decida.",
        "Non abbiate fretta, ma nemmeno troppa calma. Serve una scelta."
    ]);

    private static string NomeParlato(Ruolo ruolo) =>
        ruolo == Ruolo.Copione2 ? "Secondo Copione" : Ruoli.Nome(ruolo);

    // --- Fasi ------------------------------------------------------------

    public string Benvenuto() => Pesca("benvenuto",
    [
        "Benvenuti al villaggio. Questa sera sarò io a raccontarvi la storia. ",
        "Avvicinatevi al fuoco, e benvenuti. Stanotte vi accompagno io. ",
        "Ben arrivati, viandanti. Sedetevi: la storia di questa notte la racconto io. "
    ]) + "Guardate il vostro ruolo sul telefono, e non mostratelo a nessuno. "
       + "Quando vi chiamerò, aprite gli occhi, scegliete dal telefono in silenzio, e tornate a dormire.";

    public string CalaLaNotte(int turno) => turno == 1
        ? Pesca("primaNotte",
        [
            "Il sole tramonta, e la prima notte scende sul bosco. Abbassate i telefoni, e chiudete tutti gli occhi.",
            "Le campane suonano il vespro. È la prima notte. Giù i telefoni, e chiudete tutti gli occhi.",
            "Si fa buio, e le porte del villaggio si chiudono. Abbassate i telefoni, e chiudete gli occhi, tutti."
        ])
        : Pesca("notte",
        [
            "Le ombre tornano ad allungarsi sul villaggio. È notte. Chiudete tutti gli occhi.",
            "Si spegne l'ultima candela, e il bosco ricomincia a sussurrare. Chiudete tutti gli occhi.",
            "La nebbia scende tra le case. È di nuovo notte. Chiudete tutti gli occhi.",
            "Un altro giorno se ne va. Sbarrate le porte, e chiudete gli occhi.",
            "La luna si alza sopra i tetti. Dormite, se ci riuscite. Chiudete tutti gli occhi."
        ]);

    public string Risveglio() => Pesca("risveglio",
    [
        "Il gallo canta. Sorge il sole. Villaggio, apri gli occhi.",
        "La nebbia si dirada, e torna la luce. Villaggio, apri gli occhi.",
        "Anche questa notte è finita. Aprite gli occhi, tutti.",
        "Le campane suonano il mattino. Villaggio, svegliati.",
        "È l'alba. Aprite piano gli occhi, e guardatevi intorno."
    ]);

    /// <summary>Solo gli eventi pubblici: quelli riservati non si leggono mai.</summary>
    public string Alba(Partita p)
    {
        if (p.RisultatoNotte is not { } notte) return "";

        var morti = notte.MortiIds.Select(p.NomeDi).ToList();
        return string.Join(" ", notte.Eventi.Where(e => !e.Riservato).Select(e =>
        {
            // Stessa notizia, parole diverse. Un evento non previsto si legge com'è.
            var morto = morti.FirstOrDefault(nome => e.Testo == $"Stanotte ci ha lasciato {nome}...");
            if (morto != null)
            {
                return Pesca("morto",
                [
                    $"Stanotte ci ha lasciato {morto}.",
                    $"{morto} non ha visto l'alba.",
                    $"La porta di {morto} è rimasta chiusa. Non si aprirà più.",
                    $"Il villaggio piange {morto}.",
                    $"Manca qualcuno all'appello. {morto} non c'è più."
                ]);
            }

            return notte.NessunMorto && e.Testo == "Stanotte non è morto nessuno!"
                ? Pesca("nessuno",
                [
                    "Stanotte non è morto nessuno.",
                    "Contatevi pure: ci siete ancora tutti. Nessuno è morto, stanotte.",
                    "Una notte tranquilla. Nessuno ci ha lasciato."
                ])
                : e.Testo.Replace("...", ".");
        }));
    }

    public string? Gufo(Partita p)
    {
        var nomi = p.BallottaggioIds.Where(id => p.Giocatore(id)?.Vivo == true).Select(p.NomeDi).ToList();
        if (nomi.Count == 0) return null;

        var elenco = Elenco(nomi);
        return Pesca("gufo",
        [
            $"Il Gufo ha cantato: oggi andrà al ballottaggio {elenco}.",
            $"Avete sentito il Gufo, stanotte? Cantava per {elenco}, che oggi andrà al ballottaggio.",
            $"Il Gufo ha fatto il suo nome. Al ballottaggio, oggi, ci sarà {elenco}."
        ]);
    }

    public string ApriDibattito(int secondi)
    {
        var durata = Durata(secondi);
        return Pesca("dibattito",
        [
            $"Villaggio, è il momento di parlare. Avete {durata} per discutere, accusare e difendervi.",
            $"La piazza è vostra per {durata}. Parlate, e guardatevi bene negli occhi.",
            $"Qualcuno, qui, sta mentendo. Avete {durata} per scoprire chi.",
            $"Ora parlate. {Maiuscola(durata)}, non di più, per decidere di chi fidarvi."
        ]);
    }

    public string UltimoMinuto() => Pesca("minuto",
    [
        "Manca un minuto alla fine del dibattito.",
        "Ancora un minuto, poi si vota.",
        "Avete un ultimo minuto. Usatelo bene."
    ]);

    public string ChiudiDibattito() => Pesca("chiudi",
    [
        "Silenzio. Il tempo delle parole è finito. Ora si vota.",
        "Basta così. Avete parlato abbastanza: è il momento di votare.",
        "Fermi tutti. Adesso contano solo i voti."
    ]);

    // --- Voto ------------------------------------------------------------

    public string ApriVoto(bool orario)
    {
        var senso = Senso(orario);
        return Pesca("voto",
        [
            $"Chi andrà al rogo? Votate uno alla volta, dal telefono, {senso}.",
            $"Il rogo è pronto. Votate dal telefono, uno alla volta, {senso}.",
            $"Si decide. Un voto a testa, dal telefono, {senso}."
        ]);
    }

    public string ApriBallottaggio(IReadOnlyList<string> candidati, bool pareggio, bool orario)
    {
        var (elenco, senso) = (Elenco(candidati), Senso(orario));
        return pareggio
            ? Pesca("pareggio",
            [
                $"Il villaggio è diviso. Si vota di nuovo, solo tra {elenco}, {senso}.",
                $"Parità. Non basta: scegliete ancora, tra {elenco}, {senso}."
            ])
            : Pesca("ballottaggio",
            [
                $"Si va al ballottaggio, tra {elenco}, {senso}.",
                $"Non è finita. Al ballottaggio ci sono {elenco}. Si vota {senso}."
            ]);
    }

    public string TurnoDiVoto(string nome, bool primo) => primo
        ? Pesca("primoVoto", [$"Comincia {nome}.", $"Il primo voto è di {nome}.", $"{nome}, cominciamo da te."])
        : Pesca("turnoVoto",
            [$"Tocca a {nome}.", $"{nome}, a te.", $"Ora {nome}.", $"Sentiamo {nome}.", $"E tu, {nome}?"]);

    public string VotoDato(string votante, string votato) => Pesca("votoDato",
    [
        $"{votante} vota {votato}.",
        $"{votante} accusa {votato}.",
        $"{votante} punta il dito contro {votato}.",
        $"Per {votante} deve bruciare {votato}.",
        $"{votante} sceglie {votato}."
    ]);

    public string SollecitoVoto(string nome) => Pesca("sollecitoVoto",
    [
        $"{nome}, il villaggio aspetta il tuo voto.",
        $"{nome}, bisogna decidere.",
        $"Coraggio, {nome}. Fai un nome."
    ]);

    public string VotoConcluso() => Pesca("votato",
        ["Hanno votato tutti.", "Ecco, avete votato tutti.", "I voti ci sono tutti."]);

    public string Rogo(string? condannato) => condannato == null
        ? Pesca("nessunRogo",
        [
            "Il villaggio non ha trovato un accordo. Oggi nessuno va al rogo.",
            "Ancora parità. Il rogo resta spento, per oggi.",
            "Nessun colpevole, nessun fuoco. Oggi non brucia nessuno."
        ])
        : Pesca("rogo",
        [
            $"Il villaggio ha deciso. {condannato} va al rogo.",
            $"La sentenza è scritta. {condannato}, sali sul rogo.",
            $"Le fiamme si alzano in piazza. Addio, {condannato}."
        ]);

    // --- Fine ------------------------------------------------------------

    public string Vittoria(Partita p)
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

        return esito + chi + " " + Pesca("saluto",
        [
            "Grazie per aver giocato.",
            "E così finisce la nostra storia. Alla prossima notte.",
            "Il fuoco si spegne, e io vi saluto. Buonanotte."
        ]);
    }

    // --- Utilità ---------------------------------------------------------

    /// <summary>
    /// Pesca una variante dal mazzo di questa battuta; quando finisce lo
    /// rimescola, senza ripetere subito l'ultima detta.
    /// </summary>
    private string Pesca(string chiave, IReadOnlyList<string> frasi)
    {
        if (!_mazzi.TryGetValue(chiave, out var mazzo) || mazzo.Count == 0)
        {
            mazzo = Enumerable.Range(0, frasi.Count).OrderBy(_ => Random.Shared.Next()).ToList();
            if (mazzo.Count > 1 && _ultime.TryGetValue(chiave, out var ultima) && mazzo[^1] == ultima)
                (mazzo[0], mazzo[^1]) = (mazzo[^1], mazzo[0]);
            _mazzi[chiave] = mazzo;
        }

        var scelta = mazzo[^1];
        mazzo.RemoveAt(mazzo.Count - 1);
        _ultime[chiave] = scelta;
        return frasi[scelta];
    }

    private static string Senso(bool orario) => orario ? "in senso orario" : "in senso antiorario";

    private static string Durata(int secondi)
    {
        string[] numeri = ["zero", "un", "due", "tre", "quattro", "cinque", "sei", "sette", "otto", "nove", "dieci"];
        var minuti = secondi / 60;
        if (secondi % 60 != 0 || minuti == 0) return $"{secondi} secondi";
        if (minuti == 1) return "un minuto";
        return $"{(minuti < numeri.Length ? numeri[minuti] : minuti)} minuti";
    }

    private static string Maiuscola(string testo) => char.ToUpper(testo[0]) + testo[1..];

    private static string Elenco(IReadOnlyList<string> nomi) => nomi.Count < 2
        ? string.Concat(nomi)
        : $"{string.Join(", ", nomi.Take(nomi.Count - 1))} e {nomi[^1]}";
}
