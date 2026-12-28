using Lupus.Core;

namespace Lupus.Web.Services;

/// <summary>
/// Il Narratore AI: conduce da solo le stanze che lo hanno abilitato, con le
/// stesse API del pannello del narratore. Legge la partita per sapere chi
/// deve essere chiamato, ma parla solo con le frasi di
/// <see cref="VoceNarratore"/>, che non contengono informazioni riservate.
///
/// Ogni stanza ha una conduzione che procede in ordine: dice una frase,
/// aspetta che il dispositivo sul tavolo l'abbia pronunciata, aspetta le
/// azioni e va avanti. Se il dispositivo si spegne, tutto si ferma e riprende
/// quando torna.
/// </summary>
public sealed class NarratoreAi : BackgroundService
{
    private static readonly TimeSpan Passo = TimeSpan.FromMilliseconds(200);
    private const int SecondiSollecito = 45;
    private const int SecondiProseguire = 60;

    private readonly StanzeService _stanze;
    private readonly VoceNeurale _sintesi;
    private readonly ILogger<NarratoreAi> _logger;

    public NarratoreAi(StanzeService stanze, VoceNeurale sintesi, ILogger<NarratoreAi> logger)
    {
        _stanze = stanze;
        _sintesi = sintesi;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var stanza in _stanze.Stanze())
                {
                    if (stanza is { Avviata: false, Regia: { } futura }) _sintesi.Prepara(futura.Benvenuto);
                    if (stanza is { Avviata: true, Regia: { } regia } && regia.Inizia())
                        _ = new Conduzione(_stanze, _sintesi, stanza, regia, _logger, stoppingToken).ConduciAsync();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Arresto del server: uscita pulita.
        }
    }

    private sealed class Conduzione(
        StanzeService stanze,
        VoceNeurale sintesi,
        Stanza stanza,
        RegiaNarratore regia,
        ILogger logger,
        CancellationToken arresto)
    {
        private readonly VoceNarratore voce = new();
        private readonly Dictionary<Ruolo, string> sveglie = new();
        private string? dibattito;
        private (string Orario, string Antiorario)? votazione;
        private Partita P => stanza.Partita;
        private string Host => stanza.HostToken;

        public async Task ConduciAsync()
        {
            try
            {
                while (!regia.Terminata)
                {
                    switch (stanze.Leggi(() => P.Fase))
                    {
                        case FasePartita.NotteIntro: await PreparaNotteAsync(); break;
                        case FasePartita.Notte: await NotteAsync(); break;
                        case FasePartita.Alba: await AlbaAsync(); break;
                        case FasePartita.Giorno: await GiornoAsync(); break;
                        case FasePartita.Voto: await VotoAsync(ballottaggio: false); break;
                        case FasePartita.Ballottaggio: await VotoAsync(ballottaggio: true); break;
                        case FasePartita.Esecuzione: await EsecuzioneAsync(); break;
                        case FasePartita.Finita: await FinaleAsync(); break;
                    }

                    await AttendiAsync(Passo);
                }
            }
            catch (OperationCanceledException)
            {
                // Il narratore umano ha ripreso il controllo, o la stanza è chiusa.
            }
            catch (Exception ex)
            {
                // Al prossimo giro si riparte dalla fase in corso.
                logger.LogError(ex, "Il Narratore AI della stanza {Codice} si è interrotto.", stanza.Codice);
            }
            finally
            {
                regia.Interrompi();
            }
        }

        // --- Fasi ---------------------------------------------------------

        private async Task PreparaNotteAsync()
        {
            var turno = stanze.Leggi(() => P.Turno);
            var notte = voce.CalaLaNotte(turno);

            if (turno == 1 && !regia.Presentata)
            {
                sintesi.Prepara(regia.Benvenuto);
                Prepara(notte);
                await DiAsync(regia.Benvenuto);
                regia.Presentata = true;
                await AttendiAsync(TimeSpan.FromSeconds(15));
            }

            Prepara(notte);
            PreparaSvegliaDopo(int.MinValue);
            await DiAsync(notte);
            await AttendiAsync(TimeSpan.FromSeconds(5));
            Verifica(await stanze.IniziaNotteAsync(stanza, Host));
        }

        private async Task NotteAsync()
        {
            while (stanze.Leggi(() => P.Fase == FasePartita.Notte ? P.PassoCorrente : null) is { } passo)
                await ChiamaAsync(passo.Priorita, VoceNarratore.RuoloDaChiamare(passo));

            var risveglio = voce.Risveglio();
            Prepara(risveglio);
            await AttendiAsync(VoceNarratore.PausaTraRuoli());
            await DiAsync(risveglio);
            Verifica(await stanze.RisolviNotteAsync(stanza, Host));
        }

        /// <summary>
        /// Chiama un ruolo e aspetta che tutti i suoi passi siano chiusi. I
        /// ruoli morti o senza azioni seguono le stesse battute, con
        /// un'attesa casuale al posto della scelta.
        /// </summary>
        private async Task ChiamaAsync(int priorita, Ruolo ruolo)
        {
            if (!sveglie.Remove(ruolo, out var sveglia)) sveglia = voce.Sveglia(ruolo);
            var addormenta = voce.Addormenta(ruolo);
            Prepara(sveglia, addormenta);
            PreparaSvegliaDopo(priorita);
            await DiAsync(sveglia);

            regia.ConsumaSalto();
            regia.PrioritaChiamata = priorita;
            await stanze.NotificaAsync(stanza.Codice);

            var minimo = VoceNarratore.AttesaSimulata();
            var trascorso = TimeSpan.Zero;
            var sollecito = SecondiSollecito;

            while (stanze.Leggi(() => P.PassoCorrente is { } x && x.Priorita == priorita ? x : null) is { } passo)
            {
                if (passo.DaSimulare)
                {
                    if (trascorso >= minimo)
                    {
                        Verifica(await stanze.EseguiPassoNarratoreAsync(stanza, Host, passo.Id, null));
                        continue;
                    }
                }
                else if (regia.ConsumaSalto())
                {
                    await DecideIlCasoAsync(passo);
                    continue;
                }
                else if (trascorso.TotalSeconds >= sollecito)
                {
                    sollecito += SecondiSollecito;
                    await DiAsync(voce.SollecitoNotte());
                }

                if (!regia.PuoProseguire && trascorso.TotalSeconds >= SecondiProseguire)
                {
                    regia.PuoProseguire = true;
                    await stanze.NotificaAsync(stanza.Codice);
                }

                await AttendiAsync(Passo);
                trascorso += Passo;
            }

            regia.PrioritaChiamata = null;
            regia.PuoProseguire = false;
            await stanze.NotificaAsync(stanza.Codice);

            if (trascorso < minimo)
                await AttendiAsync(minimo - trascorso);

            await DiAsync(addormenta);
            await AttendiAsync(VoceNarratore.PausaTraRuoli());
        }

        /// <summary>
        /// Il telefono di chi deve agire non risponde e il tavolo ha scelto di
        /// proseguire: il bersaglio lo sceglie il caso, senza dirlo a nessuno.
        /// </summary>
        private async Task DecideIlCasoAsync(PassoNotte passo)
        {
            var (daScegliere, opzioni) = stanze.Leggi(() => (passo.Risultato == null, passo.OpzioniIds.ToList()));

            // Il giocatore può agire proprio adesso: un rifiuto qui è innocuo,
            // il ciclo rilegge il passo corrente.
            if (daScegliere && opzioni.Count > 0)
            {
                await stanze.EseguiPassoNarratoreAsync(
                    stanza, Host, passo.Id, opzioni[Random.Shared.Next(opzioni.Count)]);
            }

            if (stanze.Leggi(() => !passo.Completato && passo.Risultato != null))
                await stanze.ConfermaRisultatoNarratoreAsync(stanza, Host, passo.Id);
        }

        private async Task AlbaAsync()
        {
            await AnnunciaAlbaAsync();
            Verifica(await stanze.VaiAlGiornoAsync(stanza, Host));
        }

        private async Task AnnunciaAlbaAsync()
        {
            var (eventi, gufo) = stanze.Leggi(() => (voce.Alba(P), voce.Gufo(P)));
            dibattito = stanze.Leggi(() => voce.ApriDibattito(P.TimerSecondi));
            Prepara(eventi, gufo ?? "", dibattito);

            await AttendiAsync(TimeSpan.FromSeconds(1.5));
            if (eventi.Length > 0) await DiAsync(eventi);
            if (gufo != null && stanze.Leggi(() => P.Fase) == FasePartita.Alba) await DiAsync(gufo);
            await AttendiAsync(TimeSpan.FromSeconds(3));
        }

        private async Task GiornoAsync()
        {
            var durata = stanze.Leggi(() => P.TimerSecondi);
            regia.ConsumaSalto();
            var (minuto, chiudi) = (voce.UltimoMinuto(), voce.ChiudiDibattito());
            await DiAsync(dibattito ?? voce.ApriDibattito(durata));
            dibattito = null;

            // Il verso del giro si sorteggia solo all'apertura: si preparano entrambi.
            votazione = (voce.ApriVoto(orario: true), voce.ApriVoto(orario: false));
            Prepara(chiudi, votazione.Value.Orario, votazione.Value.Antiorario, minuto);

            regia.SecondiDibattito = durata;
            await stanze.NotificaAsync(stanza.Codice);

            var trascorso = TimeSpan.Zero;
            var avvisato = durata <= 90;
            while (trascorso.TotalSeconds < durata && !regia.ConsumaSalto())
            {
                await AttendiAsync(Passo);
                trascorso += Passo;
                regia.SecondiDibattito = Math.Max(0, (int)Math.Ceiling(durata - trascorso.TotalSeconds));

                if (!avvisato && durata - trascorso.TotalSeconds <= 60)
                {
                    avvisato = true;
                    // Il dibattito continua mentre il narratore parla.
                    regia.NuovaBattuta(minuto, sintesi.Prepara(minuto));
                    await stanze.NotificaAsync(stanza.Codice);
                }
            }

            regia.SecondiDibattito = null;
            await DiAsync(chiudi);
            Verifica(await stanze.ApriVotoAsync(stanza, Host));
        }

        private async Task VotoAsync(bool ballottaggio)
        {
            var apertura = stanze.Leggi(() => ballottaggio
                ? voce.ApriBallottaggio(
                    P.BallottaggioIds.Select(P.NomeDi).ToList(), stanza.BallottaggioDaPareggio, stanza.Giro.Orario)
                : votazione is { } pronta
                    ? stanza.Giro.Orario ? pronta.Orario : pronta.Antiorario
                    : voce.ApriVoto(stanza.Giro.Orario));
            votazione = null;
            await DiAsync(apertura);

            var precedente = "";
            while (stanze.Leggi(() => stanza.VotanteCorrenteId) is { } votanteId)
            {
                var nome = stanze.Leggi(() => P.NomeDi(votanteId));
                await DiAsync(precedente + voce.TurnoDiVoto(nome, precedente.Length == 0));

                regia.VotanteChiamatoId = votanteId;
                await stanze.NotificaAsync(stanza.Codice);

                var trascorso = TimeSpan.Zero;
                var sollecito = SecondiSollecito;
                string? votatoId;
                while ((votatoId = VotoDi(votanteId, ballottaggio)) == null)
                {
                    if (trascorso.TotalSeconds >= sollecito)
                    {
                        sollecito += SecondiSollecito;
                        await DiAsync(voce.SollecitoVoto(nome));
                    }

                    await AttendiAsync(Passo);
                    trascorso += Passo;
                }

                regia.VotanteChiamatoId = null;
                precedente = voce.VotoDato(nome, stanze.Leggi(() => P.NomeDi(votatoId))) + " ";
            }

            await DiAsync(precedente + voce.VotoConcluso());
            await AttendiAsync(TimeSpan.FromSeconds(2));

            var esito = ballottaggio
                ? await stanze.ChiudiBallottaggioAsync(stanza, Host)
                : await stanze.ChiudiVotoAsync(stanza, Host);
            if (!esito.Ok) throw new InvalidOperationException(esito.Errore);
        }

        private string? VotoDi(string votanteId, bool ballottaggio) =>
            (ballottaggio ? stanza.VotiBallottaggio : stanza.Voti).GetValueOrDefault(votanteId);

        private async Task EsecuzioneAsync()
        {
            await AnnunciaRogoAsync();
            Verifica(await stanze.ProssimaNotteAsync(stanza, Host));
        }

        private async Task AnnunciaRogoAsync()
        {
            await DiAsync(voce.Rogo(
                stanze.Leggi(() => P.UltimoRogoId is { } id ? P.NomeDi(id) : null)));
            await AttendiAsync(TimeSpan.FromSeconds(6));
        }

        private async Task FinaleAsync()
        {
            // La partita può finire al rogo o all'alba: prima si racconta
            // quello che è successo, poi chi ha vinto.
            if (stanze.Leggi(() => P.UltimoRogoId != null))
                await AnnunciaRogoAsync();
            else if (stanze.Leggi(() => P.RisultatoNotte != null))
                await AnnunciaAlbaAsync();

            await DiAsync(stanze.Leggi(() => voce.Vittoria(P)));
            regia.Terminata = true;
            await stanze.NotificaAsync(stanza.Codice);
        }

        // --- Voce e tempo -------------------------------------------------

        /// <summary>
        /// Prepara la chiamata del ruolo successivo. Guarda solo la
        /// composizione iniziale, mai chi è vivo o cosa può fare: altrimenti
        /// un'esitazione della voce diventerebbe un indizio.
        /// </summary>
        private void PreparaSvegliaDopo(int priorita)
        {
            var prossimo = stanze.Leggi(() => P.Giocatori.Select(g => Ruoli.Info(g.RuoloIniziale ?? g.Ruolo))
                .Where(r => r.AzioneNotturna && r.Priorita > priorita)
                .MinBy(r => r.Priorita));
            if (prossimo == null) return;

            if (!sveglie.TryGetValue(prossimo.Ruolo, out var testo))
                sveglie[prossimo.Ruolo] = testo = voce.Sveglia(prossimo.Ruolo);
            Prepara(testo);
        }

        /// <summary>Fa trovare pronto l'audio delle prossime battute.</summary>
        private void Prepara(params string[] testi)
        {
            foreach (var testo in testi) sintesi.Prepara(testo);
        }

        /// <summary>Dice una frase e aspetta che il tavolo l'abbia sentita.</summary>
        private async Task DiAsync(string testo)
        {
            while (regia.Sospesa) await RespiroAsync();

            var id = regia.NuovaBattuta(testo, sintesi.Prepara(testo));
            await stanze.NotificaAsync(stanza.Codice);

            // Il browser conferma sempre, anche se la sintesi vocale fallisce:
            // il limite serve solo se la conferma si perde per strada.
            var limite = TimeSpan.FromSeconds(30 + testo.Length * 0.2);
            var trascorso = TimeSpan.Zero;
            while (regia.StaParlando)
            {
                await RespiroAsync();
                if (!regia.VocePresente) continue;

                trascorso += Passo;
                if (trascorso > limite) regia.Conclusa(id);
            }

            await stanze.NotificaAsync(stanza.Codice);
        }

        /// <summary>Attesa che si ferma in pausa o se il tavolo resta senza voce.</summary>
        private async Task AttendiAsync(TimeSpan durata)
        {
            for (var trascorso = TimeSpan.Zero; trascorso < durata;)
            {
                await RespiroAsync();
                if (!regia.Sospesa) trascorso += Passo;
            }
        }

        private async Task RespiroAsync()
        {
            await Task.Delay(Passo, arresto);
            if (stanza.Regia != regia)
                throw new OperationCanceledException();
        }

        private static void Verifica(EsitoPasso esito)
        {
            if (!esito.Ok) throw new InvalidOperationException(esito.Errore);
        }
    }
}
