# AGENTS.md · Lupus in Tabula

File di contesto per chi lavora su questo repository. Leggilo prima di modificare il motore o la UI.

## 1. Obiettivo del progetto

Portare il vecchio narratore da terminale di **Lupus in Tabula** a un gioco web
**multiplayer in tempo reale**: il narratore conduce la partita da un dispositivo, ogni
giocatore entra dal proprio telefono e vede solo ciò che gli spetta. I telefoni possono
stare sulla stessa Wi-Fi oppure usare il link pubblico HTTPS del tunnel: il gioco è lo
stesso da qualsiasi rete.

Stato attuale:

- **Multiplayer**: stanza con codice a 5 lettere, posti reclamabili, token per dispositivo.
- **Narratore regista**: crea la stanza, avvia la partita, vede tutto, può sostituirsi a un
  giocatore e decide quando rivelare i ruoli dei morti.
- **Giocatori dal telefono**: ruolo privato, azioni notturne, voto
  del rogo e ballottaggio a giro, uno alla volta, con voti visibili a tutti in diretta.
- **Narratore AI** (facoltativo): un flag in Home e in lobby affida la conduzione al server. Il
  dispositivo resta sul tavolo, parla dagli altoparlanti con musica e suoni del bosco, sveglia
  i ruoli uno alla volta, aspetta le azioni, tiene il dibattito (5 minuti) e apre il voto.
- **Giocatori AI**: posti affidati al server che giocano come persone (azioni notturne,
  conferme, voto, ballottaggio) usando solo la vista filtrata del proprio ruolo.
- **Chat diurna "La piazza"**: se c'è almeno un AI vivo, durante il giorno gli AI commentano
  e bluffano, gli umani fanno domande o passano informazioni, gli AI rispondono, rifiutano
  o decidono se fidarsi. Senza AI la chat non compare e si va direttamente al voto.
- **Nessun account, nessun database**: le stanze vivono in memoria sul server; la partita è
  esportabile/importabile come JSON.
- **Motore separato**: `Lupus.Core` è una libreria pura, serializzabile, senza dipendenze da
  ASP.NET o dal browser.

## 2. Stack e prerequisiti

- .NET SDK **10.0.200** (target `net10.0`).
- ASP.NET Core + **Blazor Server** (interactive server, prerender disabilitato).
- CSS puro in `Lupus.Web/wwwroot/app.css`.
- JavaScript minimo in `Lupus.Web/wwwroot/js/lupus.js` per `localStorage`, download JSON,
  copia negli appunti e beep.
- Unico package NuGet esterno: `Microsoft.ML.OnnxRuntime`, per la voce del Narratore AI.

Il realtime usa i **circuiti Blazor Server** già esistenti: `StanzeService` è un singleton
che tiene le stanze e i callback dei componenti; ogni transizione notifica tutti i circuiti
iscritti alla stanza. Non c'è un secondo hub SignalR né un client JS separato. I giocatori
AI girano in un `BackgroundService` (`AiWorker`) che ogni secondo chiama
`GiocatoriAi.TickAsync`: non dipendono da un browser aperto. Anche il Narratore AI
(`NarratoreAi`) è un `BackgroundService`, ma ha bisogno di un dispositivo che parli.

## 3. Comandi

Esegui dalla root `C:\Users\miche\Desktop\PROGETTI_AI\Lupus`.

```powershell
# Build dell'intera soluzione
dotnet build Lupus.slnx

# Test del motore (harness console, 38 scenari)
dotnet run --project Lupus.Core.Tests/Lupus.Core.Tests.csproj

# Avvio web (profilo HTTP, senza certificati)
dotnet run --project Lupus.Web --launch-profile http
# narratore: http://localhost:5092
# telefoni (LAN): http://<IP-del-PC>:5092

# Tunnel: quick (URL casuale) poi eventualmente named tunnel
cloudflared tunnel --url http://localhost:5092
cloudflared tunnel run lupus

# Kestrel solo loopback, se lo vuoi raggiungibile unicamente dal tunnel
dotnet run --project Lupus.Web --no-launch-profile -- --urls http://127.0.0.1:5092

# Build del solo web
dotnet build Lupus.Web/Lupus.Web.csproj

# Eseguibile distribuibile (include wwwroot e _framework)
dotnet publish Lupus.Web/Lupus.Web.csproj -c Release
# → Lupus.Web/bin/Release/net10.0/publish/Lupus.Web.exe

# Modello della voce del narratore in Lupus.Web\voce (400 MB, fuori da git; una volta sola)
powershell -NoProfile -ExecutionPolicy Bypass -File .\scarica-voce.ps1

# Pacchetto di installazione per un altro PC (icona + test + publish self-contained)
powershell -NoProfile -ExecutionPolicy Bypass -File .\crea-pacchetto.ps1
# → Lupus-Installazione\app (generata, ignorata da git); sull'altro PC "Installa Lupus.bat"
```

> La porta 5092 e il binding `http://0.0.0.0:5092` sono in `appsettings.json` (`"Urls"`),
> quindi valgono anche per l'exe pubblicato. `"Urls"` ha la precedenza su
> `ASPNETCORE_URLS`: per legare Kestrel al loopback, quando lo raggiunge solo il tunnel,
> serve l'argomento `--urls http://127.0.0.1:5092` (vale anche per l'exe).
> `launchSettings.json` viene usato solo da `dotnet run`/IDE. L'exe dentro
> `bin\Debug\net10.0` funziona anche lanciato direttamente perché `Program.cs` abilita
> `StaticWebAssetsLoader` fuori da Development: senza quel loader partirebbe in Production
> senza `wwwroot` e servirebbe CSS e `_framework` vuoti o in errore (UI bianca e senza
> interattività). Per distribuire resta consigliato `publish`, che include `wwwroot` e non
> dipende dai sorgenti.

Se i telefoni in Wi-Fi non raggiungono il PC, apri la porta TCP 5092 nel firewall di
Windows (profilo privato). Con il tunnel **non serve**: `cloudflared` si collega in uscita
e arriva a Kestrel su `localhost`.

```powershell
New-NetFirewallRule -DisplayName "Lupus 5092" -Direction Inbound -Protocol TCP -LocalPort 5092 -Action Allow -Profile Private
```

### Accesso pubblico (Cloudflare Tunnel)

Il PC di casa resta acceso e `cloudflared` inoltra il traffico pubblico a Kestrel:

```
telefono (4G) ──https──▶ Cloudflare ──tunnel in uscita──▶ cloudflared (PC) ──▶ localhost:5092
```

- **Quick tunnel**: `cloudflared tunnel --url http://localhost:5092` → URL
  `https://<casuale>.trycloudflare.com`, cambia a ogni riavvio del tunnel, nessun account.
  Va bene anche per una serata, purché cloudflared resti acceso.
- **Named tunnel**: dominio su Cloudflare + `cloudflared tunnel login/create/route dns` +
  `config.yml` con `service: http://localhost:5092` + `cloudflared service install` per
  l'avvio automatico con Windows. URL fisso.
- `Program.cs` chiama `app.UseForwardedHeaders()` **prima** di ogni altro middleware e si
  fida solo di `127.0.0.1`/`::1` (`KnownProxies`), quindi accetta `X-Forwarded-*` solo dal
  proxy locale. Blazor vede `https` e l'host pubblico e `NavigationManager.BaseUri`
  costruisce i link giusti.
- `LinkAccesso` (scoped) usa `NavigationManager.BaseUri` per il **link pubblico** e
  `ReteHelper` per il link **solo rete locale**, mostrato come secondario quando è diverso.
- Requisiti: PC acceso, corrente e internet di casa. Se internet cade restano solo i link
  LAN. Il piano gratuito Cloudflare non ha SLA.

Il vecchio progetto console `Lupus/` resta compilabile e **non va modificato** salvo richiesta esplicita: serve come riferimento storico delle regole.

## 4. Struttura della soluzione

```
Lupus.slnx
├── Lupus/                  # vecchia app console, invariata
├── Lupus.Core/             # motore di gioco puro, riutilizzabile
├── Lupus.Core.Tests/       # harness console con scenari di regole
└── Lupus.Web/              # Blazor Server, UI italiana, stanze multiplayer

scarica-voce.ps1            # modello della voce del Narratore AI in Lupus.Web\voce (ignorata da git)
crea-pacchetto.ps1          # icona + test + publish self-contained in Lupus-Installazione\app
Lupus-Installazione/        # installa (anche cloudflared), avvia [-Online], ferma, disinstalla; LEGGIMI.txt, lupus.ico
```

Gli script `.ps1` del pacchetto restano in ASCII: PowerShell 5.1 legge i file senza BOM
come ANSI e storpierebbe le lettere accentate.

### Lupus.Core

| File | Responsabilità |
| --- | --- |
| `Ruolo.cs` | Enum `Ruolo`, record `RuoloInfo`, catalogo `Ruoli.Tutti` con nome, descrizione, priorità, fazione, icona, accento. |
| `Giocatore.cs` | Stato del giocatore: ruolo attuale/iniziale, vivo, capobranco, flag morte/trasformazione/Diavolo/trappola, registro delle copie (`CopiaDaId`, `CopiaTurno`, `CopieSubite`). |
| `Partita.cs` | Stato serializzabile: giocatori, turno, fase, passi notte, azioni, risultato, voto, ballottaggio, esito, log, timer. Contiene `Normalizza()`, `PreparaNuovaNotte()`, `AttoriDelPasso`/`AttoriDellAzione`. |
| `Modelli.cs` | Enum `FasePartita`, `EsitoPartita`, `TipoLog`, `TipoPasso`, `Potere`; classi `PassoNotte`/`AzioneNotte` (con `AttoriIds` per i ruoli duplicati), `VoceLog`, `EventoNotte`, `RisultatoNotte`, `EsitoPasso`. |
| `MotoreLupus.cs` | Tutte le transizioni di stato e le regole notturne/di voto. Unica fonte di verità. |
| `CreazionePartita.cs` | Validazione configurazione, creazione giocatori, assegnazione casuale dei ruoli (o esplicita da una mappa nome→ruolo). |
| `GiroVoto.cs` | Ordine del voto: vivo di partenza e verso casuali, poi in cerchio secondo `Partita.Giocatori` saltando i morti. |
| `VoceNarratore.cs` | Frasi e tempi del Narratore AI. Un'istanza per partita pesca le varianti da un mazzo, senza ripeterle finché non finiscono. Di notte dipendono **solo dal ruolo chiamato**; di giorno solo da informazioni pubbliche. |
| `Preset.cs` | 5 preset storici (Rapida 6, Classica 8, Villaggio 10, Caos 14, Completa 18): restano come API del motore, ma la Home non li usa più. |
| `Serializzazione.cs` | JSON con enum come stringhe, wrapper `SalvataggioPartita`, deserializzazione tollerante. |

### Lupus.Web

| File | Responsabilità |
| --- | --- |
| `Program.cs` | Registra Razor Components, `StanzeService` e `GiocatoriAi` (singleton), `AiWorker` (hosted service), `ReteHelper` (singleton), `LinkAccesso` (scoped), `ArchivioPartita`/`ArchivioSessioni` (scoped); `UseForwardedHeaders` per il tunnel; static assets; interactive server. |
| `Components/App.razor` | HTML base italiano, `prerender: false`, CSS, script `lupus.js`. |
| `Components/Pages/Home.razor` | Crea una stanza partendo da zero posti: numero di giocatori, composizione dei ruoli con +/−, nomi in riquadri disposti in cerchio con toggle 👤/🤖. Entra con codice, riprende le sessioni, importa un JSON. |
| `Components/Pages/Entra.razor` | `/entra` e `/entra/{Codice}`: inserimento codice, elenco posti, reclamo del posto, rientro, "Dimentica". |
| `Components/Pages/Gioca.razor` | `/gioca/{Codice}?t=...`: lobby, ruolo privato, azioni notturne, alba, discussione, voto, ballottaggio, esecuzione, finale. |
| `Components/Pages/PartitaGioco.razor` | `/partita/{Codice}?h=...`: dashboard narratore, lobby e link, passi notte, alba, voto live, ballottaggio, rogo, finale, diario, timer, rivelazioni, chiusura stanza. |
| `Components/Shared/PlayerPicker.razor` | Griglia di selezione con ruoli/fazioni: **solo per il narratore**. |
| `Components/Shared/PlayerTargetPicker.razor` | Griglia di selezione senza ruoli né colori di fazione: **per i giocatori**. Riceve già la lista dei bersagli leciti (al voto non c'è mai se stessi). |
| `Components/Shared/ChatLog.razor` | Log pubblico della piazza: messaggi, badge AI, orari, auto-scroll. Usato dal telefono e dal narratore. |
| `Components/Shared/VotoLive.razor` | Voto in diretta per tutti: chi è di turno, ordine del giro e riquadri dei votati con i nomi di chi li ha votati. |
| `Components/Shared/ChipRuolo.razor` | Ruolo di un giocatore **solo per il narratore**, con l'origine ("Copione diventato Lupo", da `Testi.RuoloConOrigine`). |
| `Components/Shared/IconaRuolo.razor` | Ritratto SVG del ruolo (`wwwroot/img/ruoli/<ruolo>.svg`). |
| `Components/Shared/Scena.razor` | Sfondo illustrato del villaggio; `DiNotte` attiva la palette notturna. |
| `Components/Shared/TavoloNarratore.razor` | Schermo del tavolo con il Narratore AI: **solo informazioni pubbliche** (battuta, conto alla rovescia, voto live, vivi e morti), pausa e comandi di emergenza. |
| `Components/Shared/AudioNarratore.razor` | Collega il dispositivo alla regia: sblocco dell'audio, battito, invio delle battute a `narratore.js`, scelta della voce e volumi. |
| `Components/Shared/TimerCountdown.razor` | Timer con preset, pausa/reset, beep a fine tempo, callback durata. |
| `Services/Stanza.cs` | Stato stanza: posti/token, `Posto.IsAi`, `MemorieAi`, chat della piazza (`MessaggioChat`), `Avviata`, voti, esiti, flag di rivelazione, quaderni privati. |
| `Services/StanzeService.cs` | Registro singleton: creazione (anche con indici dei posti AI), join, transizioni, azioni, voti, pareggi, `RiempiConAiAsync`, chat diurna, notifiche, pulizia 24h. |
| `Services/GiocatoriAi.cs` | Cervello dei bot + `AiWorker`: legge la vista filtrata, sceglie bersagli, conferma i risultati, vota e gestisce la chat (commenti, domande, rifiuti, fiducia nelle informazioni umane) con attese casuali. |
| `Services/NarratoreAi.cs` | Il regista: una conduzione per stanza (`Conduzione`) che percorre le fasi con le API dell'host, dice le battute, aspetta le azioni e simula quelle dei ruoli morti o senza azioni. |
| `Services/VoceNeurale.cs` | La voce del Narratore AI: Supertonic 3 su CPU con ONNX Runtime. `Prepara(testo)` divide la battuta in pezzi e li genera in coda; il browser li prende da `/voce/{id}` (id casuali). |
| `Services/RegiaNarratore.cs` | Stato della conduzione (`Stanza.Regia`, `null` con un narratore umano): battuta corrente, dispositivo che parla e suo battito, ruolo e votante chiamati, pausa, secondi del dibattito. |
| `Services/Rivincita.cs` | Il tavolo di una partita finita da riproporre nella Home ("Rigioca"). |
| `Services/StatoGiocatore.cs` | DTO e factory della vista giocatore: filtro privacy, azioni autorizzate, stato voto, info doppioni (`CopiaDaNome`, `CopiatoDaNomi`, `CompagniPasso`). |
| `Services/CerchioPosti.cs` | Coordinate dei riquadri in cerchio (ellisse senza sovrapposizioni) per le tre larghezze della Home. |
| `Services/ReteHelper.cs` | Rileva l'IPv4 LAN e costruisce gli URL `http://<ip>:5092/entra/<codice>` (fallback di rete locale). |
| `Services/LinkAccesso.cs` | Costruisce il link da dare ai telefoni sull'origine della richiesta (`NavigationManager.BaseUri`): vale in LAN e dietro il tunnel. Espone anche il link di sola rete locale. |
| `Services/ArchivioSessioni.cs` | Sessioni host/giocatore in `localStorage` (`lupus.sessioni.v1`). |
| `Services/ArchivioPartita.cs` | Export/import JSON, download, conferma, copia negli appunti. |
| `Services/Testi.cs` | Etichette italiane di fasi, vittorie e classi CSS. |
| `wwwroot/app.css` | Stile a fumetti con palette giorno/notte in variabili CSS, layout responsive, componenti narratore e telefono. |
| `wwwroot/img/` | SVG originali: 18 ritratti dei ruoli, villaggio di giorno e di notte. |
| `wwwroot/js/narratore.js` | Riproduzione della voce del server (con ripiego su `speechSynthesis`) e musica del Narratore AI, composta con Web Audio in un anello di 96 secondi; suoni del bosco (gufi, ululati, campane) sintetizzati e lanciati a caso; wake lock dello schermo. Nessun file audio. |
| `wwwroot/js/lupus.js` | `lupusStorage.save/load/remove/download/copy/beep/scrollLog`. |

> **Nota sul nome della pagina**: il componente si chiama `PartitaGioco`, non `Partita`, per evitare che la classe generata `Lupus.Web.Components.Pages.Partita` oscuri `Lupus.Core.Partita` nel codice generato. La route resta `/partita/{Codice}`.

> `Services/PartitaService.cs` è il vecchio servizio a circuito singolo: non è più registrato
> né usato. Può essere eliminato quando non serve più come riferimento.

## 5. Modello multiplayer

### Stanza e token

- `Stanza.Codice`: 5 caratteri da un alfabeto senza ambiguità (`ABCDEFGHJKLMNPQRSTUVWXYZ23456789`).
- `Stanza.HostToken`: segreto del narratore, passato in query `?h=...` e salvato in `localStorage`.
- `Posto.Token`: segreto del singolo giocatore, passato in query `?t=...` e salvato in `localStorage`.
- `Stanza.Avviata`: finché è `false` i telefoni sono in lobby e **non** vedono il ruolo.
- `Stanza.Posti`: un posto per ogni giocatore creato, con `GiocatoreId` stabile.
- `Posto.IsAi`: il posto è giocato dal server. Il token esiste (il bot agisce con quello)
  ma non viene mostrato a nessuno; il posto nasce già occupato.
- `Stanza.MemorieAi`: memoria privata per giocatore AI (sospetti, indagati, fiducia negli
  umani, messaggi già valutati). Non passa mai dalle viste dei giocatori.
- `Stanza.Chat`: messaggi pubblici della piazza, attivi solo nella fase `Giorno`; contiene
  autore, testo, turno e l'eventuale domanda/risposta. Non contiene ruoli.
- I token sono opachi e non indovinabili (GUID `N`); non c'è autenticazione oltre al token.

### Ciclo di vita

1. `Home` → `StanzeService.Crea(...)` → `CreazionePartita.Crea(...)` (i ruoli vengono
   assegnati e mescolati) → stanza in `NotteIntro` con `Avviata = false`.
2. I giocatori aprono `/entra/<codice>`, scelgono un posto libero → `UnisciAsync` genera il
   token del posto. I posti AI (`postiAi` passato a `Crea`/`CreaDaPartita`, oppure
   `RiempiConAiAsync` dalla lobby) nascono già occupati con un token che usa solo il server.
3. Il narratore apre `/partita/<codice>?h=<hostToken>` e preme **Avvia la partita** →
   `AvviaAsync` imposta `Avviata = true`; i telefoni mostrano il ruolo.
4. `IniziaNotteAsync` chiama `MotoreLupus.IniziaNotte` e azzera voti e flag di rivelazione.
   Da qui `AiWorker` fa agire i posti AI con le stesse API dei telefoni.
5. I giocatori eseguono i passi dal telefono (`EseguiPassoGiocatoreAsync`); il narratore può
   sempre eseguirli al posto loro (`EseguiPassoNarratoreAsync`). Gli AI usano lo stesso
   metodo e confermano da soli i risultati informativi.
6. `RisolviNotteAsync` → alba; `VaiAlGiornoAsync` → giorno; `ApriVotoAsync` → voto.
7. Nella fase `Giorno`, se c'è almeno un AI vivo, si apre **la piazza**: gli AI commentano
   da soli e rispondono alle domande; gli umani possono parlare e passare informazioni.
   Ogni AI valuta in privato se fidarsi. Senza AI vivi la chat resta chiusa.
8. I telefoni e gli AI votano a turno (`RegistraVotoAsync`, unico per rogo e ballottaggio;
   il narratore può supplire con `RegistraVotoNarratoreAsync`), poi il narratore chiude (`ChiudiVotoAsync`/`ChiudiBallottaggioAsync`).
9. In caso di pareggio al rogo si apre il **secondo voto** tra i più votati
   (`ApriBallottaggio`); se anche quello è in parità nessuno va al rogo (`SaltaRogo`).
   Se il Gufo ha aggiunto candidati si passa al ballottaggio (`ChiudiBallottaggioAsync`).
   Il narratore può sempre forzare o saltare il rogo dal pannello.
10. `ProssimaNotteAsync` torna a `NotteIntro` con il turno successivo.
11. `AbbandonaAsync` rimuove la stanza e notifica i telefoni, che mostrano "stanza chiusa".

### Privacy (regola d'oro)

La vista giocatore è costruita **solo** da `StatoGiocatoreFactory.Crea`. Non passare mai
direttamente `Partita` o `Giocatore` a `Gioca.razor`.

Gli **AI** seguono la stessa regola: `GiocatoriAi` legge `StanzeService.StatoDi(...)` e usa
solo `AzioneGiocatore`/`StatoVoto`/`Chat`. Non legge `Stanza.Partita` per decidere. La
memoria del bot (`Stanza.MemorieAi`) nasce dai risultati delle proprie indagini e dai
messaggi pubblici della piazza, e non viene mai serializzata verso i telefoni.

La chat è pubblica per costruzione: `MessaggioChat` non contiene ruoli né eventi riservati.
Un AI non deve mai usare la chat per svelare il ruolo altrui. I lupi possono bluffare e
difendere i compagni, ma senza dichiarare ruoli nascosti; le accuse restano sospetti. Un
lupo AI può anche accusare o votare un compagno: se non lo facesse mai, il comportamento
rivelerebbe il branco meglio di una confessione.

- `StatoGiocatore.Ruolo`/`Info` sono `null` finché `Avviata == false`.
- `GiocatorePubblico.Ruolo` è valorizzato solo per: il proprio ruolo, i morti se il narratore
  ha attivato `RivelaRuoliMorti`, il condannato se ha attivato `RivelaRuoloRogo`, e tutti
  alla fine.
- `GiocatorePubblico.Capobranco` è visibile al branco e a se stessi; `Trasformato` resta
  privato (o finale).
- `AzioneGiocatore.Risultato` è popolato solo per i passi autorizzati al giocatore.
- `EventiAlba` esclude gli eventi con `Riservato = true`.
- `StatoGiocatore.CopiaDaNome` è visibile solo al Copione stesso (lo sa subito).
  `CopiatoDaNomi` è visibile solo al copiato, solo se il suo ruolo ha un potere notturno
  (`Ruoli.Info(Ruolo).AzioneNotturna`), e solo da `Turno > CopiaTurno` (cioè dalla notte
  in cui i due si svegliano insieme), oppure alla fine. Se il ruolo copiato è passivo non
  c'è nessuna veglia condivisa: il copiato non lo scopre **mai**, nemmeno a partita finita.
  L'annuncio richiede inoltre che copiato e Copione siano vivi (o che la partita sia finita).
  I doppioni non compaiono mai in `GiocatorePubblico`: sono informazioni private.
- Il **risultato di un passo non deve rivelare ciò che il potere non dice**: la Puttana
  (e l'Imputato con potere copiato) sa con chi ha passato la notte, **non** se era un Lupo
  né che morirà. La Spia scopre solo **chi** ha puntato il bersaglio, **non** con quale
  potere: non aggiungere il ruolo dell'attore al risultato. Con i ruoli duplicati elenca il
  gruppo che ha agito insieme, ma per il branco mostra solo il capobranco: altrimenti una
  sola indagine smaschererebbe tutti i lupi. I dettagli extra vanno in
  `MotoreLupus.NotaNarratore`, che finisce solo nel diario del narratore. Vale per ogni nuovo
  potere: prima di scrivere `passo.Risultato`, chiedersi se quella frase è lecita per il
  ruolo che la legge.
- I passi dei ruoli morti e la dicitura "Copione diventato …" sono **solo del narratore**:
  il telefono non deve mai distinguere un passo simulato da uno vero.
- `StatoGiocatore.Annullato` è visibile solo all'annullato stesso.
- Il diario (`Partita.Log`) è **solo del narratore** e non viene mai serializzato verso il
  telefono.
- `PlayerPicker` espone ruoli e accenti: usalo solo nel pannello narratore. Per i giocatori
  usa `PlayerTargetPicker`.

### Autorizzazione delle azioni

`StatoGiocatoreFactory.Autorizzato(giocatore, passo)`:

- `TipoPasso.Capobranco` → qualsiasi Lupo vivo. Il passo non viene più generato (il
  capobranco è scelto a caso dal motore), ma resta gestito per i salvataggi vecchi.
- `Potere.Lupo` → qualsiasi Lupo vivo.
- altrimenti → qualsiasi membro di `passo.ElencoAttori()` (i ruoli duplicati agiscono
  insieme). Per i salvataggi vecchi `AttoriIds` è vuoto e vale il solo `AttoreId`.

In più `StanzeService` verifica sempre: token valido, fase `Notte`, giocatore vivo, passo
esistente, autorizzazione, e `Partita.PassoCorrente?.Id == passoId`.

### Voto e pareggi

- **Si vota uno alla volta**: all'apertura di ogni votazione (rogo, secondo voto,
  ballottaggio del Gufo, import a voto aperto) `Stanza.SorteggiaGiro()` sceglie a caso un
  vivo e un verso (`GiroVoto.Casuale`). Può votare solo `Stanza.VotanteCorrenteId`; il
  server rifiuta i voti fuori turno. L'ordine è quello dei posti in cerchio nella Home.
- `Stanza._voti` è `votanteId → bersaglioId`; un giocatore vota una sola volta.
- **Nessuno vota mai se stesso**, in nessuna votazione: `StatoGiocatoreFactory.CandidatiVoto`
  toglie il votante e il server rifiuta comunque l'autovoto, anche se inserito dal narratore.
- **Si vota qualunque altro vivo**: la lista è `Partita.Vivi` senza filtri di
  ruolo o fazione, a parte se stessi. Non esiste una regola speciale per il branco:
  un lupo può votare un altro lupo (anche in chat, per non scoprirsi), e il server non
  rifiuta il voto. Se la lista escludesse altri, chi guarda il tally capirebbe qualcosa
  sulle alleanze.
- Il voto è **pubblico e in diretta**: `StatoVoto.Conteggi` è sempre valorizzato e
  `VotoLive` lo mostra a tutti, con i nomi dei votanti sotto ogni votato.
- `ChiudiVotoAsync` calcola i gruppi. Se il massimo è condiviso chiama
  `MotoreLupus.ApriBallottaggio` con i più votati (più gli eventuali gufati vivi): il
  **secondo voto** avviene solo tra loro. Se anche questo finisce in parità si chiama
  `MotoreLupus.SaltaRogo` e **nessuno va al rogo** per quel turno.
- Il ballottaggio del Gufo segue lo stesso schema con `_votiBallottaggio`; `Stanza.BallottaggioDaPareggio`
  distingue il secondo voto dal ballottaggio del Gufo nella UI.
- `sceltaManuale` resta come override del narratore ("Forza il rogo"); `SaltaRogoAsync`
  permette di saltare il rogo sia dalla fase `Voto` sia dal `Ballottaggio`.
- `ApplicaVoto`/`ApplicaBallottaggio` aggiornano gli esiti mostrati ai telefoni.

### Narratore AI

`Stanza.Regia` diverso da `null` significa che conduce l'AI (`ImpostaNarratoreAiAsync`).

- **Schermo pubblico**: `PartitaGioco` nasconde ruoli, sidebar, diario, export e modale e mostra
  `TavoloNarratore`. Chi ha creato la stanza gioca anche lui: attivando il flag prima dell'avvio i
  ruoli vengono **rimescolati** (`CreazionePartita.Rimescola`), perché potrebbe averli già visti.
  "Torna al narratore umano" chiede conferma: quel pannello mostra tutto.
- **Avvio**: servono tutti i posti occupati (umani o AI), perché nessuno supplisce a un posto vuoto.
- **Chiamate**: `Sveglia(ruolo)` → si apre la chiamata (`PrioritaChiamata`) → azione → attesa →
  `Addormenta(ruolo)`. Finché il ruolo non è chiamato, `Stanza.RuoloChiamato` impedisce al telefono
  e ai bot di agire, anche se il passo è già quello corrente. Lo stesso fa `VotanteChiamato` al voto.
- **Tempi**: un'azione simulata dura 5 ± 2 secondi casuali (`AttesaSimulata`). È anche la durata
  minima delle chiamate vere: un giocatore fulmineo non deve far riconoscere quelle finte.
- **Segretezza della voce**: di notte la frase dipende solo dal ruolo, mai da nomi, numero di attori,
  morte, annullamento o trasformazione. Non usare mai `passo.Titolo`, `Istruzione` o `Risultato`:
  contengono nomi. Il singolare resta anche con i doppioni, e all'Imputato non si dice quale potere
  ha copiato. All'alba si leggono solo gli eventi non `Riservato`. I ruoli dei caduti e del
  condannato non vengono rivelati fino alla fine.
- **Varianti**: la scelta della frase è solo casuale e tutte le varianti di un ruolo dipendono solo dal
  ruolo. Non aggiungere varianti legate a morti, azioni riuscite o fase della partita.
- **Suoni**: gufi, ululati e campane hanno tempi casuali decisi dal browser. Non legarli mai a un ruolo o
  a un'azione: diventerebbero un indizio. Solo giorno e notte (pubblici) cambiano la scena sonora.
- **Timbro**: scelto a orecchio dall'utente tra nove esempi (voce M5, `Profondita` 0.93, `Ritmo` 0.97,
  `Calore` 3). Non cambiare quei valori senza farglielo riascoltare.
- **Voce in anticipo**: una frase richiede circa metà della sua durata per essere generata, quindi `Prepara`
  va chiamato appena il testo è noto. Per le chiamate della notte si guarda solo la composizione iniziale
  (`PreparaSvegliaDopo`): se dipendesse da chi è vivo, un'esitazione della voce sarebbe un indizio.
- **Ripiego**: senza modello, o se un pezzo fallisce, parla la sintesi del browser.
- **Voce e tempo**: il server aspetta che il browser confermi ogni battuta. Il dispositivo manda un
  battito ogni 3 secondi: se tace per 10, o se il tavolo mette in pausa, la partita si ferma e
  riprende da lì. Parla un solo dispositivo alla volta.
- **Attese lunghe**: sollecito generico ogni 45 secondi; dopo 60 il tavolo può premere "Prosegui senza
  aspettare" e il bersaglio lo sceglie il caso. Al voto si può votare a voce dallo schermo del tavolo.
- **Audio**: i browser fanno partire voce e musica solo dopo un tocco (scheda "Tocca per dare voce al
  narratore"). Il wake lock esiste solo su `localhost` o HTTPS: in LAN via `http://` lo schermo va
  tenuto acceso dalle impostazioni del dispositivo.

### Notifiche

- `StanzeService.Sottoscrivi(codice, callback)` e `AnnullaSottoscrizione`.
- Ogni pagina che mostra una stanza si iscrive in `OnAfterRenderAsync` e si disiscrive in
  `Dispose`.
- Le notifiche partono **fuori dal lock** e ogni callback è protetta da try/catch: un
  telefono disconnesso non deve bloccare gli altri.
- Dopo ogni mutazione chiamare `NotificaAsync`.

## 6. Flusso di gioco e macchina a stati

`FasePartita`:

```
NotteIntro → Notte → Alba → Giorno → Voto → Ballottaggio → Esecuzione → NotteIntro ...
                                                              ↘ Finita
```

- `Avvia` imposta turno 1, `NotteIntro`, prepara la notte e assegna a caso il capobranco iniziale se manca.
- `IniziaNotte` genera i `PassiNotte` in ordine di priorità. Se il capobranco è caduto o ha cambiato ruolo, ne viene scelto subito un altro a caso tra i Lupi vivi (non esiste più un passo di elezione manuale). I ruoli vivi senza nulla da fare ricevono un passo `SenzaAzione`, **aperto**, che il narratore simula come quello dei morti. Anche i ruoli i cui attori sono tutti morti ricevono un passo (`AttoreMorto = true`), **aperto**: il narratore legge "Simula l'azione del ruolo X, che è morto…", finge la chiamata e lo chiude con `EseguiPasso(p, passoId, null)`. Numero, ordine e durata delle chiamate non devono rivelare quali ruoli sono caduti. Gli attori vivi con lo stesso ruolo condividono un solo passo (`AttoriIds`), come il branco.
- `EseguiPasso(partita, passoId, bersaglioId)` registra l'azione e calcola il risultato. Se `RichiedeConferma`, il passo resta non completato e la UI mostra il risultato con un pulsante di conferma; altrimenti si completa subito.
- `ConfermaRisultato` completa un passo informativo che richiede conferma.
- `RisolviNotte` applica morti, trappole, Kamikaze, Baby Lupo, Diavolo, Copioni e calcola il risultato dell'alba. Imposta `Fase = Alba` oppure `Finita` se c'è una vittoria.
- `VaiAlGiorno` passa a `Giorno` (o `Finita` se l'esito è già deciso).
- `ApriVoto` apre il voto. `Vota` può chiudere subito il rogo oppure aprire il ballottaggio se il Gufo ha aggiunto candidati.
- `ApriBallottaggio` apre il secondo voto tra i candidati indicati (pareggio al rogo).
- `ScegliBallottaggio` esegue il rogo tra i candidati.
- `SaltaRogo` chiude il turno senza condannato (pareggio anche al secondo voto o scelta del narratore).
- `ProssimaNotte` incrementa il turno e torna a `NotteIntro`.

### API pubblica di `MotoreLupus`

`Avvia`, `IniziaNotte`, `EseguiPasso`, `ConfermaRisultato`, `RisolviNotte`, `VaiAlGiorno`, `ApriVoto`, `Vota`, `ApriBallottaggio`, `ScegliBallottaggio`, `SaltaRogo`, `ProssimaNotte`, `ControllaVittoria`, `ImpostaCapobranco`, `AssegnaCapobrancoCasuale`, `OpzioniPerPotere`, `DescrizionePotere`, `EtichettaPotere`.

### Invarianti utili

- `Partita.PassoCorrente` è il primo passo non completato.
- `Partita.NotteCompleta` è `PassiNotte.All(p => p.Completato)`.
- I passi informativi già completati hanno `Saltato = true` e `Risultato` valorizzato. Il loro `Potere` deve essere quello reale del ruolo o `Potere.Nessuno`, mai il valore predefinito `Lupo`: altrimenti il diario del narratore li attribuisce al branco.
- I passi dei ruoli morti hanno `AttoreMorto = true`, `Potere.Nessuno` e nascono con `Completato = false`: li chiude il narratore. Non vengono mostrati ai giocatori.
- I passi dei ruoli vivi senza azioni hanno `SenzaAzione = true`, nessuna opzione e `NotaAttore` (il testo per il telefono; `Istruzione` è solo per il narratore). Li chiude solo il narratore con `EseguiPasso(p, passoId, null)`; `DaSimulare` vale per morti e senza azioni. `RuoloChiamato` è il ruolo da annunciare, che per un Copione trasformato resta Copione.
- I passi annullati hanno `Annullato = true`, `Saltato = true`, `RichiedeConferma = true`, nessuna opzione e `Risultato` già valorizzato: si chiudono con `ConfermaRisultato` (narratore, "Ho capito" del telefono o AI). `EseguiPasso` li rifiuta.
- I passi che richiedono conferma hanno `RichiedeConferma = true`; dopo `EseguiPasso` hanno `Risultato` ma `Completato = false`.
- `PassoNotte.AttoriIds`/`AzioneNotte.AttoriIds` elencano tutti gli attori che agiscono insieme; `ElencoAttori()` restituisce la lista e, se è vuota (salvataggi vecchi), il solo `AttoreId`. Non leggere `AttoreId` per decidere chi può agire: usare `ElencoAttori()`.
- La copia del Copione è registrata su `Giocatore.CopiaDaId`/`CopiaTurno` (per il Copione) e su `CopieSubite`/`CopiaRuolo` (per il copiato, con il turno della copia).
- `Partita.UltimoRogoId` viene impostato da `EseguiRogo` e serve alla schermata di fine giornata. `PreparaNuovaNotte` lo azzera.
- `Partita.BallottaggioIds` contiene i candidati del Gufo durante l'alba/giorno/voto; durante il ballottaggio contiene i candidati finali (votato + gufati, oppure i più votati in caso di pareggio + gufati).
- `Partita.UltimoRogoId` resta `null` quando il rogo viene saltato o quando anche il secondo voto è in parità.
- `Partita.Esito` non nullo significa partita decisa; la fase può essere `Alba` (vittoria notturna) o `Finita`.
- Il capobranco è sempre esattamente uno tra i Lupi vivi (se ce ne sono) e viene scelto a caso all'avvio e dopo ogni morte o trasformazione del capo. `AssegnaCapobrancoCasuale` azzera i vecchi flag prima di scegliere.

## 7. Regole e correzioni rispetto alla versione console

Le regole sono state portate dalla console, correggendo i bug evidenti. Le modifiche principali:

1. **I lupi scelgono solo non-lupi**: `OpzioniPerPotere(Potere.Lupo)` esclude `Ruolo.Lupo` e l'attore stesso. La regola vale per il branco: il potere copiato dell'Imputato (`Potere.ImputatoLupo`) è un attacco solitario e può puntare anche un Lupo.
2. **Ruoli duplicati: si agisce insieme**: i passi notturni vengono generati una sola volta per ruolo, non per attore: il passo porta `AttoriIds` con tutti i vivi di quel ruolo (più `AttoreId` come attore principale) e si svegliano insieme come il branco, puntando **un solo bersaglio**. L'autorizzazione vale per qualsiasi membro del gruppo e il risultato è condiviso. Se un Copione diventa Veggente, la notte successiva c'è **un** passo Veggente con due attori; con due Guardiani la protezione è una sola; due Cacciatori condividono la trappola (se uno è in cooldown riposano entrambi); due Puttane che scelgono un Lupo muoiono entrambe; l'Imputato usa l'unione dei poteri copiati da tutti gli Imputati vivi. I due Copioni (Copione e Copione 2) restano passi separati finché non copiano, poi si raggruppano per ruolo effettivo.
3. **Trappola del Cacciatore**: se il branco attacca il bersaglio trappolato, la vittima si salva e muore il capobranco. Se l'attacco arriva dal potere copiato dell'Imputato, muoiono tutti gli Imputati che vi hanno partecipato.
4. **Kamikaze**: se il branco lo attacca, il Kamikaze sopravvive e muore il capobranco. Se è protetto dal Guardiano, la protezione ha la precedenza e non esplode.
5. **Baby Lupo**: se attaccato dal branco non muore, si trasforma in Lupo all'alba (`RuoloIniziale` conservato, `Trasformato = true`).
6. **Diavolo**: se sbranato sopravvive con `DiavoloSbranato = true`. Se viene anche votato nello stesso turno, vince da solo. Il flag viene azzerato solo dopo il rogo, non all'inizio del giorno.
7. **Copione / Copione 2**: copiano il ruolo di un giocatore e la trasformazione avviene all'alba. Il Copione diventa un **doppione** del copiato: lo sa subito (`CopiaDaId`/`CopiaTurno`) e nella sua vista vede sempre "Doppione di X", come i lupi con il branco. Il copiato non lo scopre il primo giorno: dalla notte successiva (`Turno > CopiaTurno`) vede chi ha copiato il suo ruolo, perché i due si svegliano insieme e agiscono con un solo passo condiviso. Se però il ruolo copiato **non ha un potere notturno** (Contadino e simili) non c'è nessuna veglia condivisa e il copiato non lo scopre mai, nemmeno alla fine: il riquadro del doppione non compare. Possono puntarsi a vicenda: se il bersaglio è ancora un Copione non copiano nulla e restano Copioni, potendo riprovare la notte successiva. La copia si risolve sui ruoli di inizio alba, così l'ordine dei passi non cambia l'esito.
8. **Gufo**: il suo bersaglio finisce al ballottaggio del giorno successivo. Il ballottaggio avviene tra il giocatore votato e i giocatori segnati dal Gufo, non solo tra i gufati.
9. **Cacciatore**: dopo aver piazzato una trappola, la notte successiva non può piazzarne un'altra (`TrappolaInCooldown`).
10. **Sfigato**: appare CATTIVO alle indagini (Veggente/Becchino), ma non è un Lupo e non conta per la vittoria del branco.
11. **Annullatore**: blocca il potere del bersaglio per la notte. Appena agisce, il passo del bersaglio diventa `Annullato` e il telefono lo avvisa **subito** ("Sei stato annullato!"), senza fargli scegliere nulla. Se un altro attore dello stesso ruolo è libero, il passo resta suo. I Lupi sono immuni se ci sono più lupi vivi (branco).
12. **Imputato**: copia i poteri di chi lo ha puntato quella notte e li usa subito. Se ci sono più Imputati vivi usano insieme **l'unione** dei poteri copiati da ciascuno: ogni potere genera un solo passo condiviso con tutti gli Imputati come attori. I passi dell'Imputato vengono generati solo dopo i passi con priorità inferiore a 10. Se copia il Lupo, il suo attacco può colpire anche un Lupo vero (il branco invece non può).
13. **Vittoria**: Buoni se non restano lupi; Lupi se `lupi >= altri vivi`; Pareggio se non resta nessuno; Diavolo se sbranato e votato nello stesso turno.
14. **Ruoli morti**: ogni ruolo notturno viene chiamato anche se il suo attore è morto. Il passo non produce azioni: il narratore ne simula la chiamata e prosegue, così i vivi non possono dedurre quali personaggi sono caduti dal numero o dall'ordine delle chiamate. Vale anche per i vivi che stanotte non hanno nulla da fare (Imputato senza poteri da replicare, Cacciatore a riposo, Becchino senza morti, Copione che ha già copiato): il narratore legge "Simula l'azione del ruolo X, che stanotte non fa azioni…" e il telefono dice al giocatore che non ha azioni. Così la sequenza delle chiamate è identica ogni notte. Il branco resta una chiamata unica: i lupi morti non alterano la chiamata del branco.
15. **Pareggio al rogo**: se due o più giocatori hanno lo stesso numero massimo di voti si apre un secondo voto solo tra loro (più gli eventuali gufati vivi). Se anche il secondo voto è in parità nessuno va al rogo e si passa all'esecuzione vuota. Il narratore può in ogni caso forzare o saltare il rogo.

Le priorità notturne sono in `Ruoli.Tutti` e guidano l'ordine dei passi.

## 8. UI e stato delle pagine

### `Home.razor` (creazione stanza)

- Numero giocatori, composizione dei ruoli e nomi.
- I nomi stanno in riquadri **in cerchio** (`CerchioPosti`), uno per giocatore in senso
  orario: è la disposizione al tavolo e l'ordine del giro di voto. Tre layout scelti con
  container query; nei posti stretti il toggle mostra solo l'icona.
- Ogni riquadro ha il toggle **👤 Umano / 🤖 AI**: gli indici dei posti AI vengono
  passati a `Stanze.Crea(..., postiAi)`.
- Il riepilogo mostra quanti posti sono umani e quanti AI.
- Entra con codice, riprende le sessioni, importa un JSON.

### `PartitaGioco.razor` (narratore)

- **Header**: codice stanza, fase, conteggi, rivela/nascondi ruoli, esporta, chiudi.
- **Timeline** delle fasi con stato `done/current/todo`.
- **Lobby**: link per i telefoni, posti occupati, "Libera" per un posto, "RiempiConAi" con
  **🤖 AI** su un posto libero, "Rendi umano" per un posto AI, "Avvia la partita".
- **Notte**: passo corrente, picker con ruoli, risultato con conferma, ruoli morti o senza
  azioni da simulare ("Azione simulata, prosegui"), passi annullati, log dei passi,
  "Risolvi la notte" quando `NotteCompleta`.
- **Alba**: eventi pubblici, caduti, gufati, eventi riservati, interruttore "Rivela i ruoli dei caduti".
- **Giorno**: vivi, candidati del Gufo, "Apri il voto", e la chat **La piazza** (sola
  lettura) quando c'è almeno un AI vivo.
- **Voto**: `VotoLive` con il giro, "Vota al posto di" chi è di turno, "Chiudi il voto",
  "Forza il rogo", "Salta il rogo".
- **Ballottaggio**: candidati, stesso pannello del voto, "Forza il rogo", "Salta il rogo"; il titolo è
  "Secondo voto" quando nasce da un pareggio (`BallottaggioDaPareggio`).
- **Esecuzione**: ultimo rogo (o "Nessuno va al rogo"), interruttore "Rivela il ruolo del
  condannato" solo se c'è un condannato, "Cala la notte".
- **Finita**: vincitore, riepilogo ruoli e **Rigioca** (con il Narratore AI compare sul tavolo solo dopo
  l'annuncio del vincitore): apre `/?rigioca=<codice>&h=<hostToken>` e la Home si riempie da
  `StanzeService.RivincitaDi` con nomi in ordine, posti AI, ruoli iniziali, narratore e durata del
  dibattito. La stanza finita resta aperta; la nuova ha codice e link nuovi.
- **Sidebar**: timer, elenco giocatori con stato (`🤖` AI, `📱` telefono collegato) e reveal,
  stanza/link, diario filtrabile.
- **Modale ruoli**: reveal uno alla volta (`ruoliRivelati`, non persistito).

### `Gioca.razor` (giocatore)

- **Header sticky**: stanza, nome, fase/turno, chip del proprio ruolo, stato vivo/morto.
- **Lobby**: posti e attesa, senza ruolo.
- **Ruolo**: carta con icona, fazione, descrizione, capobranco, compagni di branco e, per
  i doppioni, il riquadro **🎭 Doppione di X** (Copione) o **🎭 Il tuo ruolo ha un doppione**
  (copiato, solo dalla notte successiva alla copia e solo se il ruolo ha un potere notturno;
  per un ruolo passivo il riquadro non compare mai).
- **Notte**: una card per ogni azione autorizzata, picker senza ruoli, risultato, conferma.
  Se il giocatore è stato annullato vede subito la card "Sei stato annullato!".
  Se il passo è condiviso con altri attori, la card dice con chi ci si sveglia.
- **Alba**: eventi pubblici, caduti (ruolo solo se rivelato), gufati.
- **Giorno**: vivi, candidati e, se c'è almeno un AI vivo, la chat **La piazza**: log
  pubblico, menu "Tutti / Chiedi a <AI>", input e invio. I morti leggono ma non scrivono.
- **Voto/Ballottaggio**: `VotoLive` sempre visibile; il picker (senza se stessi) compare
  solo quando tocca a lui.
  Il secondo voto (pareggio al rogo) è etichettato come tale.
- **Esecuzione**: condannato e ruolo se rivelato.
- **Finita**: vincitore, eventi, ruoli di tutti.
- **Quaderno**: non esiste. I risultati dei propri passi si vedono nella card dell'azione
  mentre accade; ricordare le informazioni raccolte è compito del giocatore. Il diario
  completo resta solo al narratore.

### Dettagli tecnici importanti

- `App.razor` usa `prerender: false`: JS/localStorage sono disponibili in `OnAfterRenderAsync`,
  non in `OnInitialized`.
- `Program.cs` chiama `StaticWebAssetsLoader.UseStaticWebAssets` fuori da Development. È la
  rete di sicurezza per l'exe lanciato da `bin/`: senza, `MapStaticAssets` non serve
  `app.css` né `_framework/blazor.web.js` e la UI resta senza stile e senza interattività.
- Le pagine risolvono il token da query string e, se manca, da `ArchivioSessioni`.
- `app.UseForwardedHeaders()` sta in cima a `Program.cs`: dietro Cloudflare Tunnel la
  richiesta deve arrivare con schema `https` e host pubblico, altrimenti
  `NavigationManager.BaseUri` produce link `http://localhost` inutilizzabili dai telefoni.
  I proxy fidati sono solo `127.0.0.1` e `::1`: un `X-Forwarded-*` dalla LAN viene ignorato.
- I link per i telefoni passano da `LinkAccesso` (mai comporre l'URL a mano): il primario è
  l'origine della richiesta, il secondario è la LAN di `ReteHelper` e compare solo se diverso.
- `Stanze.Ottieni` va richiamato a ogni aggiornamento: la stanza può essere stata chiusa o
  sostituita.
- `Stanze.StatoDi`/`PostiPubblici`/`GiocatoreDi` prendono il lock del servizio: non leggere
  `Stanza.Partita` direttamente da un circuito mentre un altro scrive.
- `TimerCountdown` viene ricreato con `@key="TimerKey"` quando cambiano stanza/turno/fase o
  dopo un cambio manuale.
- Il timer **non** persiste i secondi rimanenti: dopo un reload riparte dalla durata
  configurata. È una scelta consapevole.
- Il diario mostra le ultime 250 voci e fa auto-scroll tramite `lupusStorage.scrollLog`.
- Su mobile il layout del giocatore è a colonna singola; il narratore resta a due colonne
  sopra i 1240px.

## 9. Persistenza

- Sessioni: chiave `lupus.sessioni.v1` (`ArchivioSessioni`), elenco di
  `SessioneBrowser { Codice, Tipo, Token, GiocatoreId, Nome, SalvataIl }`.
- Un browser può ospitare e giocare la stessa stanza (tipi diversi), ma ricorda **un solo
  giocatore per stanza**: l'ultimo posto reclamato sovrascrive il precedente.
- Export: `ArchivioPartita.ScaricaAsync` → `lupus-yyyyMMdd-HHmm.json`.
- Import: `Serializzazione.Deserializza` → `Stanze.CreaDaPartita(partita, avviata)`; se la
  partita non è in `NotteIntro` la stanza nasce già avviata e i posti sono liberi. I posti
  AI non vengono conservati: vanno riassegnati dalla lobby.
- `Partita.Normalizza()` ripara liste null dopo un import.
- `Partita.Versione` è pensato per migrazioni future.
- **Le stanze non sono persistite**: un riavvio del server le perde. `Pulizia()` rimuove le
  stanze inattive da più di 24 ore.

## 10. Test

`Lupus.Core.Tests/Program.cs` è un harness console senza framework. Copre 38 scenari:

1. Protezione del Guardiano.
2. Morte senza protezione.
3. Trappola del Cacciatore.
4. Kamikaze.
5. Baby Lupo.
6. Puttana con Lupo.
7. Annullatore sulla Veggente.
8. Diavolo.
9. Copione che copia un ruolo.
10. Copione che punta un altro Copione.
11. Copione che punta un Copione già trasformato.
12. Copione diventato Veggente: un solo passo condiviso, i due puntano insieme e vedono lo stesso risultato.
13. Copione diventato Guardiano: i due proteggono insieme la stessa persona.
14. Copione 2: il doppione funziona allo stesso modo.
15. Due Imputati usano insieme l'unione dei poteri copiati.
16. Ruoli morti chiamati con un passo da simulare.
17. Gufo e ballottaggio.
18. Pareggio al rogo: secondo voto tra i più votati.
19. Secondo voto in parità: nessuno al rogo.
20. Narratore che salta il rogo dal voto.
21. Imputato.
22. Imputato che, copiato il Lupo, sbrana un Lupo.
23. Capobranco scelto a caso tra i Lupi.
24. Capobranco rimpiazzato a caso dopo la morte.
25. Spia che non rivela il potere di chi ha puntato (e vede un solo lupo, il capobranco).
26. Serializzazione.
27. Validazione composizioni.
28. Creazione con ruoli espliciti scelti dal narratore.
29. Condizioni di vittoria.
30. Annullato avvisato subito, senza poter agire.
31. Giro del voto: ordine orario e antiorario, salto dei morti, partenza e verso casuali.
32. Ruoli morti chiamati nel posto del loro ruolo, in ogni combinazione di vivi e morti.
33. Ruoli vivi senza azioni chiamati lo stesso: stessa sequenza ogni notte.
34. Narratore AI: le battute possibili della notte sono identiche con ruoli vivi, morti o senza azioni, e non contengono nomi.
35. Narratore AI: le battute cambiano e non si ripetono finché ce ne sono altre.
36. Narratore AI: attese simulate casuali tra 3 e 7 secondi.
37. Rigioca: la composizione da riproporre è quella iniziale, anche dopo le trasformazioni.
38. Narratore AI: rimescolare i ruoli conserva la composizione e un solo capobranco.

Quando cambi una regola, aggiungi o aggiorna uno scenario qui e lancia il comando di test.

La UI multiplayer non ha test automatici: la verifica è manuale con narratore + più schede
giocatore (vedi checklist). Per gli AI basta una stanza tutta artificiale (o mista): dopo
"Inizia la notte" i passi devono chiudersi da soli e, aperto il voto, il tally deve
arrivare a "Hanno votato tutti" senza toccare i telefoni. I passi dei ruoli morti o senza
azioni li chiude comunque il narratore.

## 11. Convenzioni

- UI in **italiano**, tono da narratore di paese.
- Stile a fumetti da villaggio medievale: contorni d'inchiostro spessi, colori piatti,
  intonaco, legno e terracotta. Due palette in variabili CSS: giorno (crema) e notte (blu),
  scelta da `:root:has(.scena.notte)`. Usare le variabili, mai colori scritti a mano.
- Le illustrazioni sono SVG originali del progetto. La cartella locale `StileGrafico/`
  contiene solo riferimenti stock: non va versionata né copiata nell'app.
- Responsive per tablet e telefono.
- Nessuna dipendenza da Bootstrap o framework CSS.
- Preferire classi CSS semantiche già presenti in `app.css`; aggiungerne di nuove solo se necessario.
- Il motore non deve conoscere Blazor, JS, localStorage o HTTP.
- Le transizioni di stato passano sempre da `MotoreLupus`; la UI non modifica mai direttamente
  `Vivi`, `Ruolo`, `Fase`, ecc. (unica eccezione: flag di presentazione e `TimerSecondi`).
- Ogni nuova informazione mostrata a un giocatore passa da `StatoGiocatoreFactory`, mai da
  `Partita` o `Giocatore` grezzi.
- Non eliminare il progetto console `Lupus/`: è il riferimento storico.

## 12. Limiti attuali

- Le stanze vivono in memoria: un riavvio del server le cancella.
- Nessuna autenticazione oltre al token: chi ha il link può reclamare un posto libero. Con
  il tunnel il link è pubblico: trattalo come segreto della serata e chiudi la stanza dopo.
- Il tunnel richiede PC acceso, corrente e internet di casa; se internet cade il link
  pubblico muore e restano solo quelli LAN. Il piano gratuito Cloudflare non ha SLA.
- Quick tunnel e named tunnel non sono gestiti dall'app: cloudflared è un processo esterno
  (servizio Windows) e l'app non lo controlla.
- Un browser ricorda un solo giocatore per stanza.
- Il timer non conserva i secondi rimanenti tra reload.
- I posti AI non sono salvati nell'export JSON e non vengono ricreati dall'import.
- La chat degli AI usa template e parole chiave italiane: non capisce domande o
  informazioni fuori schema e non ha una memoria condivisa del branco.
- Il Narratore AI usa frasi pronte, non un modello linguistico, e la fluidità della voce dipende dalla
  capacità del PC che ospita: su macchine lente le frasi possono arrivare con qualche secondo di ritardo.
- Lo stato "ruolo già rivelato" nella modale non è persistito.
- Nessun test UI automatizzato.
- Il rilevamento dell'IP LAN preferisce Wi-Fi/Ethernet reali e penalizza gli adattatori
  virtuali, ma su macchine con VPN o più reti potrebbe comunque scegliere l'indirizzo
  sbagliato: in quel caso mostra il link corretto a mano.

## 13. Roadmap

1. **Persistenza server** delle stanze (in-memory con scadenza già presente, poi database)
   usando lo stesso JSON di `Serializzazione`.
2. **Reconnect robusto**: heartbeat dei telefoni, stato "connesso" reale, ripresa dopo
   sospensione del browser.
3. **QR code** nella lobby per far entrare i telefoni senza digitare il link.
4. **Test di integrazione** per autorizzazione, privacy e viste filtrate.
5. **Notifiche** (vibrazione/beep) quando il telefono deve agire o quando si apre il voto.
6. **Eliminare** `PartitaService` e i riferimenti al vecchio flusso narratore-only.
7. **AI più sveglie**: memoria condivisa del branco, valutazione dei voti precedenti e
   personalità diverse (aggressivo/prudente) senza toccare il motore.

Il motore è già serializzabile e senza stato globale: queste aggiunte non richiedono di
riscrivere le regole.

## 14. Checklist rapida prima di consegnare

```powershell
dotnet build Lupus.slnx
dotnet run --project Lupus.Core.Tests/Lupus.Core.Tests.csproj
dotnet run --project Lupus.Web --launch-profile http
```

Poi nel browser (narratore + almeno due schede giocatore):

- Home → imposta numero giocatori, ruoli e nomi → "Crea la stanza" → codice e link visibili.
- Metti almeno due righe su 🤖 AI e verifica che in lobby i posti siano già occupati e marcati AI; prova anche "RiempiConAi" su un posto libero e "Rendi umano".
- In una stanza con AI, "Avvia la partita" → "Inizia la notte" → i passi degli AI si chiudono da soli (2–5 s ciascuno); la Veggente AI conferma il risultato senza intervento.
- "Apri il voto" → si vota uno alla volta nell'ordine del giro; i voti degli AI arrivano da
  soli quando tocca a loro, fino a "Hanno votato tutti".
- Se l'Annullatore blocca qualcuno, il suo telefono mostra subito "Sei stato annullato!".
- Dopo la morte di un ruolo notturno, la notte seguente il narratore vede "Simula l'azione
  del ruolo …" e "Azione simulata, prosegui".
- Un Imputato che nessuno ha puntato viene chiamato lo stesso: il narratore vede "Simula
  l'azione…" e il suo telefono "Non hai azioni da replicare questa notte.".
- Un Copione che ha copiato un Lupo compare al narratore come "Copione diventato Lupo".
- Nella fase di giorno di una stanza con AI vivi compare **La piazza**: attendi un commento
  spontaneo di un AI (5–11 s il primo), scrivi una domanda scegliendo "Chiedi a ..." e
  verifica che risponda o rifiuti con una motivazione; scrivi un'informazione pubblica con
  un nome e un'accusa e controlla che un AI reagisca fidandosi o dubitando.
- **Narratore AI**: crea la stanza con il flag → lo schermo non mostra mai ruoli; l'avvio è rifiutato se
  manca qualcuno; dopo un tocco partono voce e musica; la notte, il dibattito, il voto e il turno
  successivo procedono senza toccare nulla. Ricarica la pagina a metà notte: la partita si ferma e
  riprende dopo il tocco. "Passate subito al voto" chiude il dibattito.
- In una stanza senza AI la chat non compare e "Apri il voto" funziona come sempre.
- Nella lobby il link primario usa l'host da cui stai scrivendo: dietro tunnel è `https://dominio`, in LAN l'IP del PC.
- Con `cloudflared tunnel --url http://localhost:5092` attivo, apri l'URL pubblico da un telefono in 4G e verifica che la lobby mostri quel dominio (non l'IP LAN).
- Apri il link in due schede → reclama due posti → i telefoni sono in lobby senza ruolo.
- "Avvia la partita" → ogni telefono vede il proprio ruolo.
- "Inizia la notte" → il giocatore di turno agisce → il passo avanza per tutti.
- Conferma un risultato informativo (Veggente) → il risultato compare nella card del telefono e poi sparisce: nessun quaderno.
- "Risolvi la notte" → alba → "Vai alla discussione" → "Apri il voto".
- Vota da due telefoni → tutti vedono i riquadri dei votati in diretta → "Chiudi il voto".
- Nella scheda del voto la lista dei candidati contiene **tutti gli altri vivi**, mai se
  stessi; chi non è di turno non può votare.
- Copione che copia la Veggente: il Copione vede subito "Doppione di <nome>"; la Veggente
  non vede nulla fino alla notte successiva, poi compare "Il tuo ruolo ha un doppione".
  La notte dopo c'è **un** passo "🔮 Veggente · <nome1> e <nome2>" e i due hanno lo
  stesso risultato.
- Doppio Guardiano o doppio Cacciatore: un solo passo condiviso, un solo bersaglio.
- Due Imputati puntati da ruoli diversi: usano insieme l'unione dei poteri copiati.
- Copione che copia un ruolo passivo (Contadino): il Copione vede "Doppione di <nome>" con
  il testo "non vi sveglierete insieme"; il copiato non vede **mai** il riquadro, né alla
  notte successiva né a partita finita.
- Pareggio al rogo → secondo voto, con un nuovo giro, tra i più votati; se resta il pareggio nessuno va al rogo.
- "Salta il rogo" dal voto o dal ballottaggio → esecuzione vuota e "Cala la notte".
- Ballottaggio del Gufo → candidati e rogo.
- "Cala la notte" → secondo turno.
- "Rivela i ruoli dei caduti" e "Rivela il ruolo del condannato" cambiano la vista dei telefoni.
- Fine partita → tutti i ruoli visibili su tutti i dispositivi.
- Esporta, ricarica, riprendi dalla home; chiudi la stanza e verifica il messaggio sui telefoni.
- Controlla la console del browser senza errori e il layout a 390px di larghezza.
