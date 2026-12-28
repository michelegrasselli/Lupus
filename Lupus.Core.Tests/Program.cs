using Lupus.Core;

int passati = 0;
int falliti = 0;

var tests = new (string Nome, Action Test)[]
{
    ("Notte base: protezione del Guardiano", NotteBaseProtezione),
    ("Notte base: morte senza protezione", NotteSenzaProtezione),
    ("Trappola: salva la vittima e uccide il capobranco", Trappola),
    ("Kamikaze: esplode e uccide il capobranco", Kamikaze),
    ("Baby Lupo: diventa Lupo", BabyLupo),
    ("Puttana: muore con un Lupo", PuttanaConLupo),
    ("Annullatore: blocca la Veggente", Annullatore),
    ("Annullatore: chi è annullato lo sa subito", AnnullatoSubito),
    ("Voto: giro casuale tra i soli vivi", GiroDelVoto),
    ("Diavolo: sopravvive e vince se votato", Diavolo),
    ("Copione: copia il ruolo", Copione),
    ("Copione: può puntare un altro Copione", CopioniSiPuntano),
    ("Copione: copia un Copione che ha già copiato", CopioneCopiaCopioneTrasformato),
    ("Copione: due Veggenti si svegliano insieme", DueVeggenti),
    ("Copione: due Guardiani proteggono insieme", () => DoppioneGuardiano(Ruolo.Copione)),
    ("Copione 2: il doppione funziona allo stesso modo", () => DoppioneGuardiano(Ruolo.Copione2)),
    ("Imputato: due Imputati usano insieme i poteri copiati", DueImputati),
    ("Ruoli morti: vengono comunque chiamati", RuoliMortiChiamati),
    ("Ruoli morti: chiamati al loro posto, non in fondo", OrdineChiamateConMorti),
    ("Ruoli vivi senza azioni: chiamati lo stesso ogni notte", SenzaAzioneChiamati),
    ("Narratore AI: la voce non distingue vivi, morti e senza azioni", VoceNarratoreRiservata),
    ("Narratore AI: le battute cambiano e non si ripetono di fila", BattuteVarie),
    ("Narratore AI: attese simulate tra 3 e 7 secondi", AtteseSimulate),
    ("Rigioca: ruoli di partenza anche dopo le trasformazioni", ComposizioneDaRigiocare),
    ("Narratore AI: rimescola i ruoli senza cambiare la composizione", RimescolaRuoli),
    ("Gufo: ballottaggio", GufoBallottaggio),
    ("Rogo: pareggio e secondo voto", PareggioAlRogo),
    ("Rogo: secondo voto in parità, nessuno al rogo", PareggioAncheAlSecondoVoto),
    ("Rogo: il narratore salta il voto", SaltaRogoDalVoto),
    ("Imputato: copia i poteri", Imputato),
    ("Imputato: il potere copiato del Lupo può sbranare un Lupo", ImputatoSbranaLupo),
    ("Capobranco: scelto a caso tra i lupi", CapobrancoCasuale),
    ("Capobranco: rimpiazzato a caso dopo la morte", CapobrancoRimpiazzato),
    ("Spia: non rivela il potere di chi ha puntato", SpiaNonRivelaPotere),
    ("Serializzazione: salva e ricarica", Salvataggio),
    ("Validazione: composizioni", Validazione),
    ("Creazione: ruoli espliciti scelti dal narratore", CreazioneRuoliEspliciti),
    ("Vittoria: condizioni base", Vittoria)
};

foreach (var (nome, test) in tests)
{
    try
    {
        test();
        Console.WriteLine($"  OK  {nome}");
        passati++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  KO  {nome}: {ex.Message}");
        falliti++;
    }
}

Console.WriteLine();
Console.WriteLine($"{passati} test superati, {falliti} falliti.");
return falliti == 0 ? 0 : 1;

// ---------------------------------------------------------------------------
// Helper
// ---------------------------------------------------------------------------

static Partita Crea(params (string Nome, Ruolo Ruolo)[] giocatori)
{
    var p = new Partita();
    foreach (var (nome, ruolo) in giocatori)
    {
        p.Giocatori.Add(new Giocatore { Nome = nome, Ruolo = ruolo });
    }

    MotoreLupus.Avvia(p);
    return p;
}

static void Notte(Partita p)
{
    MotoreLupus.IniziaNotte(p);
    Require(p.Fase == FasePartita.Notte, "La partita non è entrata in fase notte.");
}

static void EseguiNotte(Partita p, Func<PassoNotte, string?> scelta)
{
    int guardia = 0;

    while (!p.NotteCompleta)
    {
        Require(guardia++ < 200, "Troppi passi notturni: possibile ciclo infinito.");

        var passo = p.PassoCorrente;
        Require(passo != null, "Nessun passo corrente nonostante la notte non sia completa.");

        // I ruoli morti o senza azioni si simulano senza bersaglio, quelli annullati si
        // chiudono con la sola conferma.
        if (passo.DaSimulare)
        {
            Require(MotoreLupus.EseguiPasso(p, passo.Id, null).Ok, "Il ruolo doveva essere simulabile.");
            continue;
        }

        if (passo.Annullato)
        {
            Require(!MotoreLupus.EseguiPasso(p, passo.Id, p.Giocatori[0].Id).Ok,
                "Un ruolo annullato non deve poter agire.");
            MotoreLupus.ConfermaRisultato(p, passo.Id);
            continue;
        }

        var targetId = scelta(passo) ?? passo.OpzioniIds.FirstOrDefault();
        Require(targetId != null, $"Nessun bersaglio disponibile per {passo.Titolo}.");

        var esito = MotoreLupus.EseguiPasso(p, passo.Id, targetId);
        Require(esito.Ok, $"Passo '{passo.Titolo}': {esito.Errore}");

        if (!passo.Completato)
            MotoreLupus.ConfermaRisultato(p, passo.Id);
    }

    var risultato = MotoreLupus.RisolviNotte(p);
    Require(risultato.Ok, $"Risoluzione notte: {risultato.Errore}");
}

static string? Nome(Partita p, string nome) => p.PerNome(nome)?.Id;

static void Require(bool condizione, string messaggio)
{
    if (!condizione) throw new Exception(messaggio);
}

static Giocatore G(Partita p, string nome) =>
    p.PerNome(nome) ?? throw new Exception($"Giocatore '{nome}' non trovato.");

// ---------------------------------------------------------------------------
// Test
// ---------------------------------------------------------------------------

static void NotteBaseProtezione()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Anna").Vivo, "Anna doveva essere protetta.");
    Require(p.RisultatoNotte!.NessunMorto, "Non doveva morire nessuno.");
    Require(p.PassiNotte.Any(x => x.Potere == Potere.Veggente && x.Risultato?.Contains("CATTIVO") == true),
        "La Veggente doveva vedere il Lupo come CATTIVO.");
}

static void NotteSenzaProtezione()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Bruno"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(!G(p, "Anna").Vivo, "Anna doveva morire.");
    Require(p.RisultatoNotte!.MortiIds.Contains(G(p, "Anna").Id), "Anna doveva essere nel report.");
}

static void Trappola()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Cacciatore", Ruolo.Cacciatore),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Cacciatore => Nome(p, "Anna"),
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Anna").Vivo, "La trappola doveva salvare Anna.");
    Require(!G(p, "Lupo").Vivo, "Il capobranco doveva morire nella trappola.");
    Require(p.Esito == EsitoPartita.Buoni, "Senza lupi, i buoni dovevano vincere.");
}

static void Kamikaze()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Kamikaze", Ruolo.Kamikaze),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Kamikaze"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Kamikaze").Vivo, "Il Kamikaze doveva sopravvivere.");
    Require(!G(p, "Lupo").Vivo, "Il capobranco doveva morire nell'esplosione.");
}

static void BabyLupo()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Cucciolo", Ruolo.BabyLupo),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Cucciolo"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Cucciolo").Vivo, "Il Baby Lupo non doveva morire.");
    Require(G(p, "Cucciolo").Ruolo == Ruolo.Lupo, "Il Baby Lupo doveva trasformarsi.");
    Require(p.RisultatoNotte!.TrasformatiIds.Contains(G(p, "Cucciolo").Id), "Trasformazione assente dal report.");
}

static void PuttanaConLupo()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Puttana", Ruolo.Puttana),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Puttana => Nome(p, "Lupo"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(!G(p, "Puttana").Vivo, "La Puttana doveva morire dopo la notte con il Lupo.");
    Require(!G(p, "Anna").Vivo, "Anna doveva essere sbranata.");

    // Privacy: la Puttana non deve sapere di aver scelto un Lupo, né che
    // morirà. Il dettaglio resta nel diario del narratore.
    var passoPuttana = p.PassiNotte.First(x => x.Potere == Potere.Puttana);
    var risultato = passoPuttana.Risultato ?? "";

    Require(risultato.Contains(G(p, "Lupo").Nome),
        "La Puttana deve comunque sapere chi ha scelto.");
    Require(!risultato.Contains("è un Lupo", StringComparison.OrdinalIgnoreCase),
        $"Il risultato della Puttana rivela il Lupo: '{risultato}'");
    Require(!risultato.Contains("morirà", StringComparison.OrdinalIgnoreCase),
        $"Il risultato della Puttana anticipa la morte: '{risultato}'");
    Require(!risultato.Contains("Attenzione", StringComparison.OrdinalIgnoreCase),
        $"Il risultato della Puttana è troppo allarmante: '{risultato}'");

    Require(p.Log.Any(v => v.Testo.Contains("Solo narratore", StringComparison.OrdinalIgnoreCase)),
        "Il narratore deve comunque vedere nel diario che il bersaglio era un Lupo.");
}

static void Annullatore()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Annullatore", Ruolo.Annullatore),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Annullatore => Nome(p, "Veggente"),
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    var passoVeggente = p.PassiNotte.First(x => x.Potere == Potere.Veggente);
    Require(passoVeggente.Saltato, "La Veggente doveva essere annullata.");
    Require(passoVeggente.Risultato?.Contains("annullato") == true, "Manca il messaggio di annullamento.");
    Require(!p.AzioniNotte.Any(x => x.Potere == Potere.Veggente), "La Veggente non doveva registrare azioni.");
    Require(!G(p, "Anna").Vivo, "Anna doveva morire.");
}

static void Diavolo()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Diavolo", Ruolo.Diavolo),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Diavolo"),
        Potere.Veggente => Nome(p, "Diavolo"),
        _ => null
    });

    Require(G(p, "Diavolo").Vivo, "Il Diavolo doveva sopravvivere allo sbrano.");
    Require(G(p, "Diavolo").DiavoloSbranato, "Il flag DiavoloSbranato doveva essere attivo.");
    Require(p.RisultatoNotte!.NessunMorto, "Non doveva morire nessuno.");

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    var esito = MotoreLupus.Vota(p, G(p, "Diavolo").Id);
    Require(esito.Ok, esito.Errore);
    Require(p.Esito == EsitoPartita.Diavolo, "Il Diavolo doveva vincere.");
}

static void Copione()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Copione", Ruolo.Copione),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        Potere.Copione => Nome(p, "Veggente"),
        _ => null
    });

    Require(G(p, "Copione").Vivo, "Il Copione doveva essere vivo.");
    Require(G(p, "Copione").Ruolo == Ruolo.Veggente, "Il Copione doveva diventare Veggente.");
    Require(G(p, "Copione").Trasformato, "Il flag Trasformato doveva essere attivo.");
}

static void ComposizioneDaRigiocare()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Copione", Ruolo.Copione),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.BabyLupo),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Bruno"),
        Potere.Veggente => Nome(p, "Lupo"),
        Potere.Copione => Nome(p, "Veggente"),
        _ => null
    });

    Require(G(p, "Copione").Trasformato && G(p, "Bruno").Trasformato, "Copione e Baby Lupo dovevano trasformarsi.");

    var ruoli = CreazionePartita.ComposizioneIniziale(p);
    Require(ruoli.Count == 5 && ruoli[Ruolo.Copione] == 1 && ruoli[Ruolo.BabyLupo] == 1
            && ruoli[Ruolo.Lupo] == 1 && ruoli[Ruolo.Veggente] == 1 && ruoli[Ruolo.Contadino] == 2,
        "Si rigioca con i ruoli distribuiti all'inizio, non con quelli trasformati.");
}

static void CopioniSiPuntano()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Copione", Ruolo.Copione),
        ("Copione2", Ruolo.Copione2),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino));

    Notte(p);

    var passoCopione = p.PassiNotte.First(x => x.Potere == Potere.Copione);
    Require(passoCopione.OpzioniIds.Contains(G(p, "Copione2").Id),
        "Il Copione deve poter puntare l'altro Copione.");

    var passoCopione2 = p.PassiNotte.First(x => x.Potere == Potere.Copione2);
    Require(passoCopione2.OpzioniIds.Contains(G(p, "Copione").Id),
        "Il Copione 2 deve poter puntare l'altro Copione.");

    // Si puntano a vicenda: nessuno dei due ha ancora copiato, quindi
    // entrambi restano Copioni.
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Copione => Nome(p, "Copione2"),
        Potere.Copione2 => Nome(p, "Copione"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Copione").Vivo, "Il Copione doveva essere vivo.");
    Require(G(p, "Copione").Ruolo == Ruolo.Copione,
        "Chi punta un Copione che non ha ancora copiato deve restare un Copione.");
    Require(G(p, "Copione2").Ruolo == Ruolo.Copione2,
        "Chi punta un Copione che non ha ancora copiato deve restare un Copione.");
    Require(!G(p, "Copione").Trasformato,
        "Un Copione che punta un Copione non deve risultare trasformato.");

    var risultato = p.PassiNotte.First(x => x.Potere == Potere.Copione).Risultato ?? "";
    Require(risultato.Contains("ancora un Copione", StringComparison.OrdinalIgnoreCase),
        $"Il Copione deve sapere di essere rimasto tale: '{risultato}'");
}

static void CopioneCopiaCopioneTrasformato()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Copione", Ruolo.Copione),
        ("Copione2", Ruolo.Copione2),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino));

    Notte(p);

    // Il Copione 2 copia la Veggente, il Copione punta il Copione 2. La copia
    // si risolve sui ruoli di inizio alba: il Copione resta Copione, mentre
    // il Copione 2 diventa Veggente.
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Copione => Nome(p, "Copione2"),
        Potere.Copione2 => Nome(p, "Veggente"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Copione").Ruolo == Ruolo.Copione,
        "Chi punta un Copione deve restare Copione anche se quello copia qualcun altro.");
    Require(G(p, "Copione2").Ruolo == Ruolo.Veggente,
        "Il Copione 2 doveva diventare Veggente.");
    Require(G(p, "Copione2").Trasformato,
        "Il Copione 2 doveva risultare trasformato.");
}

static void DueVeggenti()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Copione", Ruolo.Copione),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    // Prima notte: il Copione copia la Veggente.
    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Bruno"),
        Potere.Copione => Nome(p, "Veggente"),
        Potere.Veggente => Nome(p, "Lupo"),
        Potere.Guardiano => Nome(p, "Anna"),
        _ => null
    });

    var copione = G(p, "Copione");
    var veggente = G(p, "Veggente");

    Require(copione.Ruolo == Ruolo.Veggente,
        "Il Copione doveva diventare Veggente.");
    Require(copione.CopiaDaId == veggente.Id,
        "Il Copione deve sapere di aver copiato il ruolo della Veggente.");
    Require(veggente.CopieSubite.Any(c => c.CopioneId == copione.Id && c.Turno == 1),
        "La Veggente deve avere il registro della copia subita.");
    Require(p.Turno == 1,
        "Il copiato non deve scoprire la copia nel turno stesso: la vista filtra su Turno > CopiaTurno.");

    // Si passa alla notte successiva.
    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    var rogo = MotoreLupus.Vota(p, Nome(p, "Carla")!);
    Require(rogo.Ok, $"Rogo non riuscito: {rogo.Errore}");
    MotoreLupus.ProssimaNotte(p);
    MotoreLupus.IniziaNotte(p);

    var passiVeggente = p.PassiNotte.Where(x => x.Potere == Potere.Veggente).ToList();
    Require(passiVeggente.Count == 1,
        $"Con due Veggenti vivi deve esserci un solo passo condiviso, trovati {passiVeggente.Count}.");

    var passo = passiVeggente[0];
    Require(passo.ElencoAttori().Count == 2,
        "Il passo Veggente deve avere entrambi i doppioni come attori.");
    Require(passo.ElencoAttori().Contains(copione.Id) && passo.ElencoAttori().Contains(veggente.Id),
        "Il passo condiviso deve includere sia il Copione sia la Veggente.");
    Require(!passo.OpzioniIds.Contains(copione.Id) && !passo.OpzioniIds.Contains(veggente.Id),
        "Nessuno dei due Veggenti deve poter puntare se stesso o il suo doppione.");
    Require(p.Turno == 2,
        "Dalla notte successiva il copiato è al corrente della copia (Turno > CopiaTurno).");

    // I due puntano lo stesso bersaglio: un solo passo, un solo risultato.
    EseguiNotte(p, p2 => p2.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        Potere.Guardiano => Nome(p, "Anna"),
        _ => null
    });

    Require(passo.Risultato != null && passo.Risultato.Contains("CATTIVO"),
        "Il risultato condiviso deve essere lo stesso per i due Veggenti.");
}

static void DoppioneGuardiano(Ruolo ruoloCopione)
{
    var nomeCopione = "Copione";
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        (nomeCopione, ruoloCopione),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Carla"),
        Potere.Copione or Potere.Copione2 => Nome(p, "Guardiano"),
        Potere.Guardiano => Nome(p, "Bruno"),
        _ => null
    });

    var copione = G(p, nomeCopione);
    Require(copione.Ruolo == Ruolo.Guardiano,
        $"{Ruoli.Nome(ruoloCopione)} doveva diventare Guardiano.");
    Require(copione.CopiaDaId == G(p, "Guardiano").Id,
        $"{Ruoli.Nome(ruoloCopione)} deve sapere di aver copiato il Guardiano.");

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    var rogo = MotoreLupus.Vota(p, Nome(p, "Bruno")!);
    Require(rogo.Ok, $"Rogo non riuscito: {rogo.Errore}");
    MotoreLupus.ProssimaNotte(p);
    MotoreLupus.IniziaNotte(p);

    var passi = p.PassiNotte.Where(x => x.Potere == Potere.Guardiano).ToList();
    Require(passi.Count == 1,
        $"I due Guardiani devono avere un solo passo condiviso, trovati {passi.Count}.");
    Require(passi[0].ElencoAttori().Count == 2,
        "Il passo condiviso deve avere entrambi i Guardiani come attori.");

    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        _ => null
    });

    Require(G(p, "Anna").Vivo,
        "I due Guardiani dovevano proteggere insieme la stessa persona.");
}

static void DueImputati()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Imputato1", Ruolo.Imputato),
        ("Imputato2", Ruolo.Imputato),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino));

    Notte(p);

    // La Veggente punta il primo Imputato, il Guardiano il secondo: i due
    // Imputati devono usare insieme l'unione dei poteri copiati.
    while (!p.NotteCompleta)
    {
        var passo = p.PassoCorrente!;

        var targetId = passo.Potere switch
        {
            Potere.Lupo => Nome(p, "Bruno"),
            Potere.Veggente => Nome(p, "Imputato1"),
            Potere.Guardiano => Nome(p, "Imputato2"),
            Potere.ImputatoVeggente => Nome(p, "Lupo"),
            Potere.ImputatoGuardiano => Nome(p, "Anna"),
            _ => passo.OpzioniIds.FirstOrDefault()
        };

        var esito = MotoreLupus.EseguiPasso(p, passo.Id, targetId);
        Require(esito.Ok, $"Passo '{passo.Titolo}': {esito.Errore}");
        if (!passo.Completato) MotoreLupus.ConfermaRisultato(p, passo.Id);
    }

    var passi = p.PassiNotte
        .Where(x => x.Potere is Potere.ImputatoVeggente or Potere.ImputatoGuardiano)
        .ToList();

    Require(passi.Count == 2,
        $"Due Imputati devono generare i due poteri copiati insieme, trovati {passi.Count}.");

    foreach (var passo in passi)
    {
        Require(passo.ElencoAttori().Count == 2,
            $"Il passo {Etichetta(passo.Potere)} deve essere condiviso dai due Imputati.");
    }

    var risultato = MotoreLupus.RisolviNotte(p);
    Require(risultato.Ok, $"Risoluzione notte: {risultato.Errore}");
    Require(G(p, "Anna").Vivo, "Il potere copiato del Guardiano doveva proteggere Anna.");
}

static string Etichetta(Potere potere) => potere.ToString();

static void RuoliMortiChiamati()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Becchino", Ruolo.Becchino),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    // Prima notte: il branco sbrana la Veggente, il Guardiano protegge il Lupo.
    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Veggente"),
        Potere.Guardiano => Nome(p, "Lupo"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(!G(p, "Veggente").Vivo, "La Veggente doveva morire la prima notte.");

    // Il passo informativo del Becchino non deve avere il Potere predefinito
    // (Lupo), altrimenti il risultato viene attribuito al branco.
    var passoBecchinoNotte1 = p.PassiNotte.First(x => x.AttoreId == G(p, "Becchino").Id);
    Require(passoBecchinoNotte1.Potere == Potere.Becchino,
        $"Il passo del Becchino ha Potere {passoBecchinoNotte1.Potere}, non Becchino.");

    // Giorno e rogo di Anna, così la seconda notte ha due morti.
    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    var esito = MotoreLupus.Vota(p, Nome(p, "Anna")!);
    Require(esito.Ok, esito.Errore);
    Require(p.Esito == null, "La partita non doveva finire dopo il primo rogo.");

    MotoreLupus.ProssimaNotte(p);
    Notte(p);

    var veggente = G(p, "Veggente");
    var passoVeggente = p.PassiNotte.FirstOrDefault(x => x.AttoreId == veggente.Id);
    Require(passoVeggente != null, "La Veggente morta doveva essere chiamata lo stesso.");
    Require(!passoVeggente!.Completato,
        "Il passo della Veggente morta deve restare aperto: il narratore la chiama.");
    Require(passoVeggente.AttoreMorto,
        "Il passo della Veggente morta doveva essere marcato come segnaposto.");
    Require(passoVeggente.Potere == Potere.Nessuno,
        $"Il segnaposto del morto ha Potere {passoVeggente.Potere}, non Nessuno.");
    Require(passoVeggente.Istruzione.Contains("Simula l'azione") && passoVeggente.Istruzione.Contains("morto"),
        "Il narratore deve leggere che va simulata l'azione di un ruolo morto.");

    var passoBecchino = p.PassiNotte.FirstOrDefault(x => x.AttoreId == G(p, "Becchino").Id);
    Require(passoBecchino != null && !passoBecchino.Completato,
        "Il Becchino vivo doveva avere il suo passo giocabile.");

    var passoGuardiano = p.PassiNotte.FirstOrDefault(x => x.AttoreId == G(p, "Guardiano").Id);
    Require(passoGuardiano != null && !passoGuardiano.Completato,
        "Il Guardiano vivo doveva avere il suo passo giocabile.");

    // La notte si chiude solo dopo aver simulato anche la Veggente.
    EseguiNotte(p, passo => passo.Potere == Potere.Lupo ? Nome(p, "Bruno") : null);
    Require(passoVeggente.Completato && passoVeggente.Saltato,
        "La chiamata simulata doveva chiudere il passo.");
}

/// <summary>
/// Prova tutte le combinazioni di vivi e morti tra i ruoli notturni: i morti
/// vanno chiamati nel posto del loro ruolo, mai raccolti in fondo alla notte.
/// </summary>
static void OrdineChiamateConMorti()
{
    var ordine = Ruoli.Tutti.Where(r => r.AzioneNotturna).OrderBy(r => r.Priorita)
        .Select(r => r.Ruolo).ToList();
    var mortali = ordine.Where(r => r != Ruolo.Lupo).ToList();

    for (int maschera = 0; maschera < 1 << mortali.Count; maschera++)
    {
        // Contadini in coda per non chiudere la partita, ruoli in ordine
        // inverso per non far coincidere posti e priorità.
        var p = Crea(ordine.AsEnumerable().Reverse().Select(r => (r.ToString(), r))
            .Concat(Enumerable.Range(0, 20).Select(i => ($"Contadino {i}", Ruolo.Contadino)))
            .ToArray());
        for (int i = 0; i < mortali.Count; i++)
        {
            if ((maschera & (1 << i)) != 0) G(p, mortali[i].ToString()).Vivo = false;
        }

        Notte(p);

        var chiamati = new List<string>();
        while (p.PassoCorrente is { } passo)
        {
            var nome = p.NomeDi(passo.AttoreId);
            if (chiamati.LastOrDefault() != nome) chiamati.Add(nome);

            // Tutti puntano l'Imputato quando possono, così anche lui agisce.
            var imputato = G(p, nameof(Ruolo.Imputato)).Id;
            var bersaglio = passo.DaSimulare ? null
                : passo.OpzioniIds.Contains(imputato) && passo.Potere != Potere.Annullatore ? imputato
                : passo.OpzioniIds.Last();
            var esito = MotoreLupus.EseguiPasso(p, passo.Id, bersaglio);
            Require(esito.Ok, $"{passo.Titolo}: {esito.Errore}");
            if (!passo.Completato) MotoreLupus.ConfermaRisultato(p, passo.Id);
        }

        Require(chiamati.SequenceEqual(ordine.Select(r => r.ToString())),
            $"Ordine alterato dai morti: {string.Join(", ", chiamati)}.");
    }
}

/// <summary>
/// Chi è vivo ma non ha nulla da fare viene chiamato comunque: la sequenza
/// delle chiamate deve essere identica ogni notte, vivi o morti.
/// </summary>
static void SenzaAzioneChiamati()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Cacciatore", Ruolo.Cacciatore),
        ("Becchino", Ruolo.Becchino),
        ("Imputato", Ruolo.Imputato),
        ("Copione", Ruolo.Copione),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino),
        ("Dario", Ruolo.Contadino),
        ("Elena", Ruolo.Contadino));
    var ordine = new[] { "Cacciatore", "Lupo", "Becchino", "Imputato", "Copione" };

    PassoNotte Passo(string nome) => p.PassiNotte.Single(x => x.AttoreId == G(p, nome).Id);
    void ControllaChiamate() => Require(
        p.PassiNotte.Select(x => p.NomeDi(x.AttoreId)).SequenceEqual(ordine),
        $"Notte {p.Turno}: chiamate {string.Join(", ", p.PassiNotte.Select(x => p.NomeDi(x.AttoreId)))}.");
    void ControllaSenzaAzione(string nome)
    {
        var passo = Passo(nome);
        Require(passo.SenzaAzione && !passo.AttoreMorto && passo.OpzioniIds.Count == 0,
            $"{nome} non doveva avere azioni nella notte {p.Turno}.");
        Require(passo.Istruzione.Contains("Simula l'azione") && passo.Istruzione.Contains("non fa azioni"),
            "Il narratore deve leggere che va simulata l'azione.");
        Require(!string.IsNullOrWhiteSpace(passo.NotaAttore), "Il giocatore deve sapere che non ha azioni.");
    }
    void Giornata(string condannato)
    {
        MotoreLupus.VaiAlGiorno(p);
        MotoreLupus.ApriVoto(p);
        Require(MotoreLupus.Vota(p, Nome(p, condannato)!).Ok, "Il rogo doveva riuscire.");
        MotoreLupus.ProssimaNotte(p);
        Notte(p);
    }
    string? Scelta(PassoNotte passo) => passo.Potere switch
    {
        Potere.Lupo => p.Turno == 1 ? Nome(p, "Anna") : Nome(p, "Bruno"),
        Potere.Cacciatore => Nome(p, "Elena"),
        Potere.Copione => Nome(p, "Dario"),
        _ => null
    };

    Notte(p);
    Require(!Passo("Becchino").Completato, "Il Becchino va chiamato anche senza morti.");
    ControllaSenzaAzione("Becchino");
    EseguiNotte(p, Scelta);
    ControllaSenzaAzione("Imputato");
    Require(Passo("Imputato").NotaAttore!.Contains("non hai azioni da replicare", StringComparison.OrdinalIgnoreCase),
        "L'Imputato deve leggere che non ha azioni da replicare.");
    ControllaChiamate();

    // Seconda notte: il Cacciatore riposa e il Copione è ormai un Contadino.
    Giornata("Carla");
    ControllaSenzaAzione("Cacciatore");
    ControllaSenzaAzione("Copione");
    EseguiNotte(p, Scelta);
    ControllaChiamate();

    // Terza notte: Imputato e Copione trasformato sono morti, nulla cambia.
    G(p, "Copione").Vivo = false;
    Giornata("Imputato");
    Require(Passo("Copione").AttoreMorto, "Il Copione trasformato e morto va simulato come morto.");
    Require(Passo("Copione").Titolo.Contains("Copione ·"), "Va chiamato come Copione, non col ruolo copiato.");
    ControllaChiamate();
}

static void VoceNarratoreRiservata()
{
    // Tutti i ruoli notturni in partita: la prima notte sono vivi, poi muoiono
    // quasi tutti e il Copione ha già copiato.
    var notturni = Ruoli.Tutti.Where(r => r.AzioneNotturna).Select(r => r.Ruolo).ToList();
    var giocatori = notturni.Select(r => ($"Nome{(int)r}", r))
        .Concat(Enumerable.Range(1, 6).Select(i => ($"Paesano{i}", Ruolo.Contadino)))
        .ToArray();
    var p = Crea(giocatori);

    var voce = new VoceNarratore();
    var chiamate = 0;

    List<string> Copione(bool giocaLaNotte)
    {
        var battute = new List<string>();
        int? precedente = null;
        while (p.PassoCorrente is { } passo)
        {
            // Come il Narratore AI: una sola chiamata per tutti i passi del ruolo.
            if (passo.Priorita != precedente)
            {
                var ruolo = VoceNarratore.RuoloDaChiamare(passo);
                var sveglia = voce.Sveglia(ruolo);
                Require(VoceNarratore.ModiDiSvegliare(ruolo).Any(m =>
                        VoceNarratore.Domande(ruolo).Any(d => sveglia == $"{m} {d}")),
                    $"Battuta fuori copione: '{sveglia}'.");
                Require(VoceNarratore.ModiDiAddormentare(ruolo).Contains(voce.Addormenta(ruolo)),
                    "Battuta fuori copione.");

                // Tutto ciò che la voce può dire a questo ruolo.
                battute.AddRange(VoceNarratore.ModiDiSvegliare(ruolo));
                battute.AddRange(VoceNarratore.Domande(ruolo));
                battute.AddRange(VoceNarratore.ModiDiAddormentare(ruolo));
                chiamate++;
                precedente = passo.Priorita;
            }

            if (passo.DaSimulare) MotoreLupus.EseguiPasso(p, passo.Id, null);
            else if (passo.Risultato == null)
                MotoreLupus.EseguiPasso(p, passo.Id,
                    giocaLaNotte && passo.OpzioniIds.Contains(Nome(p, "Paesano1")!)
                        ? Nome(p, "Paesano1")
                        : passo.OpzioniIds[0]);
            if (!passo.Completato) MotoreLupus.ConfermaRisultato(p, passo.Id);
        }
        return battute;
    }

    Notte(p);
    var primaNotte = Copione(true);
    Require(chiamate == notturni.Count, $"Dovevano essere chiamati tutti i ruoli: {chiamate}.");

    foreach (var g in p.Giocatori.Where(g => notturni.Contains(g.Ruolo) && g.Ruolo != Ruolo.Lupo)) g.Vivo = false;
    p.Fase = FasePartita.NotteIntro;
    Notte(p);
    Require(p.PassiNotte.Count(x => x.AttoreMorto) == notturni.Count - 1, "I ruoli dovevano essere morti.");
    var secondaNotte = Copione(false);

    Require(primaNotte.SequenceEqual(secondaNotte), "Le chiamate cambiano quando i ruoli sono morti.");
    Require(!primaNotte.Any(b => p.Giocatori.Any(g => b.Contains(g.Nome))), "La voce ha detto il nome di un giocatore.");

    // All'alba si leggono solo gli eventi pubblici.
    p.RisultatoNotte = new RisultatoNotte();
    p.RisultatoNotte.MortiIds.Add(Nome(p, "Paesano1")!);
    p.AggiungiEvento(p.RisultatoNotte, "Stanotte ci ha lasciato Paesano1...");
    p.AggiungiEvento(p.RisultatoNotte, "Paesano2 è il Diavolo", true);
    for (int i = 0; i < 20; i++)
    {
        var alba = voce.Alba(p);
        Require(alba.Contains("Paesano1") && !alba.Contains("Paesano2") && !alba.Contains("Diavolo"),
            $"Alba inattesa: '{alba}'.");
    }
}

static void BattuteVarie()
{
    var voce = new VoceNarratore();
    string? precedente = null;
    var dette = new HashSet<string>();

    for (int i = 0; i < 60; i++)
    {
        var frase = voce.Risveglio();
        Require(frase != precedente, "Il narratore ripete due volte di fila la stessa frase.");
        precedente = frase;
        dette.Add(frase);
        if (i == 4) Require(dette.Count == 5, "Una frase torna prima che le altre siano state dette.");
    }

    // Le varianti con i nomi devono sempre dire chi vota e chi è votato.
    for (int i = 0; i < 20; i++)
    {
        var voto = voce.VotoDato("Anna", "Bruno");
        Require(voto.Contains("Anna") && voto.Contains("Bruno"), $"Voto poco chiaro: '{voto}'.");
        Require(voce.Rogo("Carla").Contains("Carla"), "Il rogo deve dire il nome.");
        Require(voce.TurnoDiVoto("Dario", i % 2 == 0).Contains("Dario"), "Il turno deve dire il nome.");
    }
}

static void AtteseSimulate()
{
    var attese = Enumerable.Range(0, 500).Select(_ => VoceNarratore.AttesaSimulata().TotalSeconds).ToList();
    Require(attese.All(a => a is >= 3 and <= 7), "L'attesa deve stare tra 3 e 7 secondi.");
    Require(attese.Max() - attese.Min() > 2, "L'attesa deve variare ogni volta.");
}

static void RimescolaRuoli()
{
    var p = Crea(
        ("A", Ruolo.Lupo), ("B", Ruolo.Lupo), ("C", Ruolo.Veggente), ("D", Ruolo.Guardiano),
        ("E", Ruolo.Contadino), ("F", Ruolo.Contadino), ("G", Ruolo.Contadino));
    var prima = p.Giocatori.Select(g => g.Ruolo).ToList();
    var cambiata = false;

    for (int i = 0; i < 50; i++)
    {
        CreazionePartita.Rimescola(p);
        var dopo = p.Giocatori.Select(g => g.Ruolo).ToList();
        Require(dopo.Order().SequenceEqual(prima.Order()), "La composizione è cambiata.");
        Require(p.Giocatori.Count(g => g.Capobranco) == 1 && p.Capobranco!.Ruolo == Ruolo.Lupo,
            "Il capobranco deve essere un solo Lupo.");
        cambiata |= !dopo.SequenceEqual(prima);
    }

    Require(cambiata, "I ruoli non vengono mai rimescolati.");
}

static void AnnullatoSubito()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Annullatore", Ruolo.Annullatore),
        ("Guardiano 1", Ruolo.Guardiano),
        ("Guardiano 2", Ruolo.Guardiano),
        ("Imputato", Ruolo.Imputato),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino));

    // Un solo Guardiano annullato: il passo resta giocabile dall'altro.
    Notte(p);
    var passo = p.PassoCorrente!;
    Require(passo.Potere == Potere.Annullatore, "L'Annullatore doveva essere il primo.");
    Require(MotoreLupus.EseguiPasso(p, passo.Id, G(p, "Guardiano 1").Id).Ok, "Annullamento non riuscito.");
    Require(MotoreLupus.EAnnullato(p, G(p, "Guardiano 1")), "Il Guardiano 1 doveva risultare annullato subito.");
    Require(!MotoreLupus.EAnnullato(p, G(p, "Guardiano 2")), "Il Guardiano 2 non era annullato.");
    Require(!p.PassiNotte.First(x => x.Potere == Potere.Guardiano).Annullato,
        "Con un Guardiano libero il passo doveva restare giocabile.");
    EseguiNotte(p, x => x.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        _ => null
    });
    Require(G(p, "Anna").Vivo, "Il Guardiano libero doveva proteggere Anna.");

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    MotoreLupus.SaltaRogo(p);
    MotoreLupus.ProssimaNotte(p);

    // Il Lupo solitario non è immune: il suo passo si annulla all'istante.
    Notte(p);
    Require(MotoreLupus.EseguiPasso(p, p.PassoCorrente!.Id, G(p, "Lupo").Id).Ok, "Annullamento non riuscito.");
    var branco = p.PassiNotte.First(x => x.Potere == Potere.Lupo);
    Require(branco.Annullato && !branco.Completato && branco.OpzioniIds.Count == 0,
        "Il passo del Lupo doveva essere annullato subito e ancora da chiamare.");
    EseguiNotte(p, _ => null);
    Require(p.RisultatoNotte!.NessunMorto, "Il Lupo annullato non doveva sbranare nessuno.");
}

static void GiroDelVoto()
{
    var p = Crea(
        ("Anna", Ruolo.Contadino),
        ("Lupo", Ruolo.Lupo),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino),
        ("Dario", Ruolo.Contadino));
    G(p, "Bruno").Vivo = false;

    var orario = GiroVoto.Crea(p, G(p, "Carla").Id, true);
    Require(string.Join(",", orario.Ordine.Select(p.NomeDi)) == "Carla,Dario,Anna,Lupo",
        "Il giro orario doveva partire da Carla e saltare i morti.");

    var antiorario = GiroVoto.Crea(p, G(p, "Carla").Id, false);
    Require(string.Join(",", antiorario.Ordine.Select(p.NomeDi)) == "Carla,Lupo,Anna,Dario",
        "Il giro antiorario doveva andare al contrario.");

    var partenze = new HashSet<string>();
    var versi = new HashSet<bool>();
    for (int i = 0; i < 300; i++)
    {
        var giro = GiroVoto.Casuale(p);
        partenze.Add(giro.Ordine[0]);
        versi.Add(giro.Orario);
        Require(giro.Ordine.Count == 4 && giro.Ordine.Distinct().Count() == 4,
            "Ogni vivo deve votare una volta sola.");
    }
    Require(partenze.Count == 4, "Ogni vivo doveva poter iniziare il giro.");
    Require(versi.Count == 2, "Il verso doveva cambiare.");
}

static void GufoBallottaggio()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Gufo", Ruolo.Gufo),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Bruno"),
        Potere.Gufo => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(p.BallottaggioIds.Contains(G(p, "Anna").Id), "Anna doveva essere mandata al ballottaggio.");

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);
    var esito = MotoreLupus.Vota(p, G(p, "Carla").Id);
    Require(esito.Ok, esito.Errore);
    Require(p.Fase == FasePartita.Ballottaggio, "Doveva iniziare il ballottaggio.");

    esito = MotoreLupus.ScegliBallottaggio(p, G(p, "Anna").Id);
    Require(esito.Ok, esito.Errore);
    Require(!G(p, "Anna").Vivo, "Anna doveva andare al rogo.");
}

static void PareggioAlRogo()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Guardiano", Ruolo.Guardiano),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);

    var esito = MotoreLupus.ApriBallottaggio(p, new[] { G(p, "Anna").Id, G(p, "Bruno").Id });
    Require(esito.Ok, esito.Errore);
    Require(p.Fase == FasePartita.Ballottaggio, "Il pareggio doveva aprire il secondo voto.");
    Require(p.BallottaggioIds.Count == 2, "Il secondo voto deve avere solo i due più votati.");

    esito = MotoreLupus.ScegliBallottaggio(p, G(p, "Anna").Id);
    Require(esito.Ok, esito.Errore);
    Require(!G(p, "Anna").Vivo, "Anna doveva andare al rogo.");
    Require(p.Fase == FasePartita.Esecuzione, "Dopo il rogo si passa all'esecuzione.");
}

static void PareggioAncheAlSecondoVoto()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Guardiano", Ruolo.Guardiano),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);

    var esito = MotoreLupus.ApriBallottaggio(p, new[] { G(p, "Anna").Id, G(p, "Bruno").Id });
    Require(esito.Ok, esito.Errore);

    esito = MotoreLupus.SaltaRogo(p);
    Require(esito.Ok, esito.Errore);
    Require(p.Fase == FasePartita.Esecuzione, "Dopo il pareggio si passa all'esecuzione vuota.");
    Require(p.UltimoRogoId == null, "Non doveva esserci un condannato.");
    Require(p.TotaleVivi == 6, "Nessuno doveva morire.");
}

static void SaltaRogoDalVoto()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Guardiano", Ruolo.Guardiano),
        ("Veggente", Ruolo.Veggente),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Anna"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    MotoreLupus.VaiAlGiorno(p);
    MotoreLupus.ApriVoto(p);

    var esito = MotoreLupus.SaltaRogo(p);
    Require(esito.Ok, esito.Errore);
    Require(p.Fase == FasePartita.Esecuzione, "Il salto del rogo porta all'esecuzione vuota.");
    Require(p.UltimoRogoId == null, "Non doveva esserci un condannato.");
    Require(p.TotaleVivi == 6, "Nessuno doveva morire.");
}

static void Imputato()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Imputato", Ruolo.Imputato),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Imputato"),
        Potere.Guardiano => Nome(p, "Imputato"),
        Potere.Veggente => Nome(p, "Imputato"),
        Potere.ImputatoLupo => Nome(p, "Anna"),
        Potere.ImputatoGuardiano => Nome(p, "Bruno"),
        Potere.ImputatoVeggente => Nome(p, "Lupo"),
        _ => null
    });

    Require(G(p, "Imputato").Vivo, "L'Imputato doveva essere protetto.");
    Require(!G(p, "Anna").Vivo, "Anna doveva morire per il potere copiato del Lupo.");
    Require(G(p, "Bruno").Vivo, "Bruno doveva essere protetto dal potere copiato.");

    var passiImputato = p.PassiNotte.Where(x => x.AttoreId == G(p, "Imputato").Id).ToList();
    Require(passiImputato.Count == 3, $"L'Imputato doveva avere 3 poteri, ne ha {passiImputato.Count}.");
    Require(passiImputato.Any(x => x.Potere == Potere.ImputatoVeggente &&
                                   x.Risultato?.Contains("CATTIVO") == true),
        "Il potere copiato della Veggente doveva vedere il Lupo come CATTIVO.");
}

static void ImputatoSbranaLupo()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Lupo2", Ruolo.Lupo),
        ("Imputato", Ruolo.Imputato),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino),
        ("Dario", Ruolo.Contadino));

    Notte(p);

    // Il branco può scegliere solo non-lupi, ma il potere copiato dell'Imputato
    // è un attacco solitario: può colpire anche un Lupo vero.
    var opzioniBranco = MotoreLupus.OpzioniPerPotere(p, G(p, "Lupo"), Potere.Lupo);
    Require(!opzioniBranco.Contains(G(p, "Lupo").Id) &&
            !opzioniBranco.Contains(G(p, "Lupo2").Id),
        "Il branco non deve poter sbranare un Lupo.");

    var opzioniImputato = MotoreLupus.OpzioniPerPotere(p, G(p, "Imputato"), Potere.ImputatoLupo);
    Require(opzioniImputato.Contains(G(p, "Lupo").Id) &&
            opzioniImputato.Contains(G(p, "Lupo2").Id),
        "L'Imputato doveva poter puntare un Lupo con il potere copiato.");
    Require(!opzioniImputato.Contains(G(p, "Imputato").Id),
        "L'Imputato non doveva poter puntare se stesso.");

    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Imputato"),
        Potere.Guardiano => Nome(p, "Imputato"),
        Potere.ImputatoLupo => Nome(p, "Lupo"),
        // Il Guardiano ha puntato l'Imputato, che quindi copia anche la
        // protezione: la usiamo su Anna per non salvare proprio il Lupo.
        Potere.ImputatoGuardiano => Nome(p, "Anna"),
        _ => null
    });

    Require(!G(p, "Lupo").Vivo, "Il potere copiato dell'Imputato doveva sbranare il Lupo.");
    Require(G(p, "Imputato").Vivo, "L'Imputato doveva essere protetto dal Guardiano.");
}

static void CapobrancoCasuale()
{
    // Ruoli fissi: A e B sono i due Lupi. Se il capobranco fosse sempre il
    // primo lupo della lista, uscirebbe sempre A.
    var composizione = new Dictionary<Ruolo, int>
    {
        [Ruolo.Lupo] = 2,
        [Ruolo.Veggente] = 1,
        [Ruolo.Contadino] = 3
    };
    var nomi = new[] { "A", "B", "C", "D", "E", "F" };
    var scelti = new HashSet<string>();

    for (int i = 0; i < 100; i++)
    {
        var p = CreazionePartita.Crea(nomi, composizione, assegnaCasualmente: false);

        var capi = p.Giocatori.Where(g => g.Capobranco).ToList();
        Require(capi.Count == 1, $"Ci deve essere un solo capobranco, trovati {capi.Count}.");
        Require(capi[0].Vivo && capi[0].Ruolo == Ruolo.Lupo,
            "Il capobranco deve essere un Lupo vivo.");
        scelti.Add(capi[0].Nome);
    }

    Require(scelti.SetEquals(new[] { "A", "B" }),
        $"Il capobranco doveva variare tra i Lupi, scelti: {string.Join(", ", scelti)}.");
}

static void CapobrancoRimpiazzato()
{
    // Tre Lupi (A, B, C). A viene mandato al rogo: il nuovo capobranco deve
    // essere scelto a caso tra B e C, mai restare il morto.
    var composizione = new Dictionary<Ruolo, int>
    {
        [Ruolo.Lupo] = 3,
        [Ruolo.Veggente] = 1,
        [Ruolo.Contadino] = 4
    };
    var nomi = new[] { "A", "B", "C", "D", "E", "F", "G", "H" };
    var scelti = new HashSet<string>();

    for (int i = 0; i < 100; i++)
    {
        var p = CreazionePartita.Crea(nomi, composizione, assegnaCasualmente: false);
        MotoreLupus.ImpostaCapobranco(p, G(p, "A").Id);

        p.Fase = FasePartita.Giorno;
        MotoreLupus.ApriVoto(p);
        var esito = MotoreLupus.Vota(p, G(p, "A").Id);
        Require(esito.Ok, esito.Errore);
        Require(!G(p, "A").Vivo, "A doveva andare al rogo.");
        Require(p.Esito == null, "La partita non doveva finire con il rogo di A.");

        var capi = p.Giocatori.Where(g => g.Capobranco).ToList();
        Require(capi.Count == 1, $"Ci deve essere un solo capobranco, trovati {capi.Count}.");
        Require(capi[0].Vivo && capi[0].Ruolo == Ruolo.Lupo,
            "Il nuovo capobranco deve essere un Lupo vivo.");
        Require(capi[0].Nome != "A", "Il capobranco morto non deve restare in carica.");
        scelti.Add(capi[0].Nome);
    }

    Require(scelti.SetEquals(new[] { "B", "C" }),
        $"Il nuovo capobranco doveva variare tra B e C, scelti: {string.Join(", ", scelti)}.");
}

static void SpiaNonRivelaPotere()
{
    var p = Crea(
        ("Lupo1", Ruolo.Lupo),
        ("Lupo2", Ruolo.Lupo),
        ("Spia", Ruolo.Spia),
        ("Anna", Ruolo.Veggente),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino),
        ("Dario", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Bruno"),
        Potere.Veggente => Nome(p, "Bruno"),
        Potere.Spia => Nome(p, "Bruno"),
        _ => null
    });

    var passoSpia = p.PassiNotte.First(x => x.Potere == Potere.Spia);
    var risultato = passoSpia.Risultato ?? "";

    // La Spia deve sapere chi ha puntato Bruno (Anna), ma non che Anna è la
    // Veggente. Il branco resta una voce sola: se la Spia vedesse tutti i lupi,
    // una sola indagine smaschererebbe il branco.
    Require(risultato.Contains("Anna"), $"La Spia non vede chi ha puntato Bruno: '{risultato}'");
    Require(!risultato.Contains("Veggente", StringComparison.OrdinalIgnoreCase),
        $"La Spia scopre anche il potere di chi ha puntato: '{risultato}'");

    var lupiVisibili = new[] { "Lupo1", "Lupo2" }.Count(risultato.Contains);
    Require(lupiVisibili == 1,
        $"La Spia deve vedere un solo lupo (il capobranco), ne vede {lupiVisibili}: '{risultato}'");
}

static void Salvataggio()
{
    var p = Crea(
        ("Lupo", Ruolo.Lupo),
        ("Veggente", Ruolo.Veggente),
        ("Guardiano", Ruolo.Guardiano),
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Contadino),
        ("Carla", Ruolo.Contadino));

    Notte(p);
    EseguiNotte(p, passo => passo.Potere switch
    {
        Potere.Lupo => Nome(p, "Anna"),
        Potere.Guardiano => Nome(p, "Bruno"),
        Potere.Veggente => Nome(p, "Lupo"),
        _ => null
    });

    var json = Serializzazione.Serializza(p);
    var ricaricata = Serializzazione.Deserializza(json);
    Require(ricaricata != null, "La partita non è stata deserializzata.");
    Require(ricaricata!.Giocatori.Count == p.Giocatori.Count, "Numero giocatori diverso.");
    Require(ricaricata.Turno == p.Turno, "Turno diverso.");
    Require(ricaricata.Fase == p.Fase, "Fase diversa.");
    Require(ricaricata.Log.Count == p.Log.Count, "Log diverso.");
    Require(ricaricata.RisultatoNotte?.MortiIds.Count == p.RisultatoNotte?.MortiIds.Count, "Report diverso.");
}

static void Validazione()
{
    var composizione = new Dictionary<Ruolo, int>
    {
        [Ruolo.Lupo] = 2,
        [Ruolo.Veggente] = 1,
        [Ruolo.Contadino] = 3
    };

    var errori = CreazionePartita.Valida(6, composizione, new[] { "A", "B", "C", "D", "E", "F" });
    Require(errori.Count == 0, $"Composizione valida ma errori: {string.Join(" ", errori)}");

    var troppiLupi = new Dictionary<Ruolo, int>
    {
        [Ruolo.Lupo] = 4,
        [Ruolo.Contadino] = 2
    };
    errori = CreazionePartita.Valida(6, troppiLupi, new[] { "A", "B", "C", "D", "E", "F" });
    Require(errori.Count > 0, "Una composizione con troppi lupi doveva essere rifiutata.");

    var nomiDuplicati = CreazionePartita.Valida(6, composizione, new[] { "A", "A", "C", "D", "E", "F" });
    Require(nomiDuplicati.Count > 0, "I nomi duplicati dovevano essere rifiutati.");
}

static void CreazioneRuoliEspliciti()
{
    var p = CreazionePartita.CreaDaRuoli(new List<(string, Ruolo)>
    {
        ("Anna", Ruolo.Contadino),
        ("Bruno", Ruolo.Lupo),
        ("Carla", Ruolo.Veggente),
        ("Dario", Ruolo.Lupo),
        ("Elena", Ruolo.Contadino),
        ("Fabio", Ruolo.Contadino)
    });

    Require(p.Giocatori.Count == 6, $"Dovevano esserci 6 giocatori, ce ne sono {p.Giocatori.Count}.");
    Require(G(p, "Anna").Ruolo == Ruolo.Contadino, "Anna doveva restare Contadino.");
    Require(G(p, "Bruno").Ruolo == Ruolo.Lupo, "Bruno doveva essere Lupo.");
    Require(G(p, "Carla").Ruolo == Ruolo.Veggente, "Carla doveva essere la Veggente.");
    Require(G(p, "Dario").Ruolo == Ruolo.Lupo, "Dario doveva essere Lupo.");

    var rifiutata = false;
    try
    {
        CreazionePartita.CreaDaRuoli(new List<(string, Ruolo)>
        {
            ("Anna", Ruolo.Lupo),
            ("Anna", Ruolo.Contadino),
            ("Carla", Ruolo.Contadino),
            ("Dario", Ruolo.Contadino)
        });
    }
    catch (ArgumentException)
    {
        rifiutata = true;
    }

    Require(rifiutata, "Un elenco con nomi duplicati doveva essere rifiutato.");
}

static void Vittoria()
{
    var p = new Partita();
    p.Giocatori.Add(new Giocatore { Nome = "Lupo", Ruolo = Ruolo.Lupo });
    p.Giocatori.Add(new Giocatore { Nome = "Anna", Ruolo = Ruolo.Contadino });
    MotoreLupus.Avvia(p);
    Require(p.Esito == EsitoPartita.Lupi, "Con 1 lupo e 1 buono dovevano vincere i lupi.");

    var p2 = new Partita();
    p2.Giocatori.Add(new Giocatore { Nome = "Anna", Ruolo = Ruolo.Contadino });
    p2.Giocatori.Add(new Giocatore { Nome = "Bruno", Ruolo = Ruolo.Contadino });
    MotoreLupus.Avvia(p2);
    Require(p2.Esito == EsitoPartita.Buoni, "Senza lupi dovevano vincere i buoni.");
}
