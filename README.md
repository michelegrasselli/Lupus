# 🐺 Lupus in Tabula · Multiplayer

Applicazione web per giocare a **Lupus in Tabula** con i telefoni: il narratore conduce
la partita da un dispositivo, ogni giocatore entra dal proprio telefono — anche da
un'altra rete — e vede solo il proprio ruolo, le proprie azioni notturne e il proprio voto.

Niente carta, niente appunti, niente account: la stanza vive sul server e si raggiunge
con un codice a 5 lettere.

## Requisiti

- [.NET SDK 10.0.200](https://dotnet.microsoft.com/) o superiore (target `net10.0`).
- Un browser moderno su narratore e giocatori.
- I telefoni possono stare sulla **stessa Wi-Fi** del narratore oppure usare il **link
  pubblico** del tunnel: il gioco funziona anche in 4G.

Nessun database, nessun account, un solo package NuGet esterno (ONNX Runtime, per la voce del narratore).

## Avvio rapido

Dalla root del repository:

```powershell
# Avvia l'app web (profilo HTTP, senza certificati)
dotnet run --project Lupus.Web --launch-profile http
```

L'app ascolta su `http://0.0.0.0:5092`:

- narratore: <http://localhost:5092>
- telefoni, stessa Wi-Fi: `http://<IP-del-PC>:5092` (l'app mostra l'indirizzo corretto nella home)
- telefoni, qualsiasi rete: l'URL `https://...` del tunnel, indicato come **Link pubblico**
  nella lobby del narratore

### Accesso pubblico con Cloudflare Tunnel

L'app resta accesa sul PC di casa e `cloudflared` apre una connessione **in uscita** verso
Cloudflare: non serve port forwarding, IP statico o porta aperta nel firewall. Cloudflare
inoltra le richieste a Kestrel su `http://localhost:5092`.

Requisiti: PC accesso, corrente elettrica e internet di casa attiva. Se internet cade, il
tunnel si chiude e restano validi solo i link di rete locale.

**Fase 1 · quick tunnel (prova veloce)**

```powershell
cloudflared tunnel --url http://localhost:5092
```

cloudflared stampa un URL `https://<parole-a-caso>.trycloudflare.com`. Non richiede account e
può bastare anche per la serata della partita, **a patto di non riavviare cloudflared**:
l'URL cambia solo quando il tunnel riparte. Per un indirizzo stabile nel tempo serve il
named tunnel.

Se non hai un dominio, il quick tunnel è la strada più rapida. Un dominio `.it`/`.com` costa
circa 10 € all'anno e si sposta su Cloudflare gratis (cambiando i nameserver).

**Fase 2 · named tunnel (URL fisso)**

Serve un dominio gestito da Cloudflare. Una volta sola:

```powershell
cloudflared tunnel login
cloudflared tunnel create lupus
cloudflared tunnel route dns lupus lupus.<tuo-dominio>
```

Poi un file `%USERPROFILE%\.cloudflared\config.yml`:

```yaml
tunnel: lupus
credentials-file: C:\Users\<utente>\.cloudflared\<id-tunnel>.json

ingress:
  - hostname: lupus.<tuo-dominio>
    service: http://localhost:5092
  - service: http_status:404
```

Avvio e installazione come servizio Windows (parte da solo all'accensione del PC):

```powershell
cloudflared tunnel run lupus                        # prova manuale
cloudflared service install                          # servizio, usa config.yml
sc.exe query cloudflared                             # stato del servizio
```

Con il named tunnel l'URL è sempre lo stesso; il link mostrato nella lobby usa da solo
l'host pubblico (arriva da `NavigationManager.BaseUri`), quindi non va aggiornato a mano.

**Cosa cambia tra i due**

| | Quick tunnel | Named tunnel |
| --- | --- | --- |
| URL | casuale, cambia a ogni avvio | fisso sul tuo dominio |
| Account Cloudflare | non serve | serve, con dominio |
| Uso consigliato | prove e serata senza dominio | URL stabile nel tempo |
| Limiti | cambia URL a ogni riavvio del tunnel | serve un dominio su Cloudflare |

Il piano gratuito Cloudflare non ha costi per questo uso, ma non offre SLA: il tunnel può
cadere se cade internet o se Cloudflare ha un disservizio. In quel caso chi è in casa può
sempre usare il link di rete locale mostrato sotto quello pubblico.

**Sovrascrivere la porta di Kestrel**

`appsettings.json` imposta `"Urls": "http://0.0.0.0:5092"`. Per un uso solo-tunnel puoi
legare Kestrel al loopback senza toccare il file:

```powershell
dotnet run --project Lupus.Web --no-launch-profile -- --urls http://127.0.0.1:5092
```

Con l'eseguibile pubblicato: `.\Lupus.Web.exe --urls http://127.0.0.1:5092`. Serve
l'argomento `--urls`: la variabile `ASPNETCORE_URLS` **non basta**, perché `"Urls"` di
`appsettings.json` ha la precedenza e il server resterebbe aperto anche alla rete locale.
`dotnet run --launch-profile http` resta il comando comodo per lo sviluppo in LAN.

### Eseguibile (publish)

Per ottenere un `.exe` avviabile con doppio clic (con CSS, JavaScript e Blazor inclusi):

```powershell
dotnet publish Lupus.Web/Lupus.Web.csproj -c Release
```

Poi avvia:

```powershell
.\Lupus.Web\bin\Release\net10.0\publish\Lupus.Web.exe
```

> **Attenzione:** non avviare l'exe dentro `bin\Debug\net10.0`. Quella cartella è
> l'output intermedio di build: non contiene `wwwroot` né `_framework`, quindi l'app
> parte sulla porta 5000 e serve CSS/JS vuoti o in errore. Usa `dotnet run` per lo
> sviluppo oppure `dotnet publish` per l'eseguibile.

### Installazione su un altro PC

La cartella `Lupus-Installazione` contiene tutto ciò che serve per portare il gioco su un
PC **senza .NET**: il runtime è incluso (publish self-contained `win-x64`), e c'è anche il modello della
voce: in tutto circa 520 MB.

```powershell
# rigenera l'icona, lancia i test del motore, scarica la voce se manca e ricrea Lupus-Installazione\app
powershell -NoProfile -ExecutionPolicy Bypass -File .\crea-pacchetto.ps1
```

Poi copia l'intera cartella `Lupus-Installazione` sull'altro PC e lancia
`Installa Lupus.bat`:

- copia il gioco in `%LOCALAPPDATA%\Lupus`;
- crea i collegamenti "Lupus in Tabula" (Desktop e Start) e "Lupus - Spegni il server";
- registra la voce in *App installate*;
- se `cloudflared` manca, propone di scaricarlo dalla release ufficiale (firma Authenticode
  di Cloudflare verificata) e crea il collegamento "Lupus in Tabula (online)";
- propone di aprire la porta 5092 nel firewall.

"Lupus in Tabula" accende il server ridotto a icona e apre `http://localhost:5092`.
"Lupus in Tabula (online)" (`avvia.ps1 -Online`) accende anche un quick tunnel
(`--logfile %TEMP%\lupus-tunnel.log`), ne legge l'indirizzo `trycloudflare.com`,
aspetta che risponda e apre il narratore lì: la lobby dà così ai telefoni il link
pubblico. Se il tunnel non risponde, apre in locale e mostra l'indirizzo in un avviso.
`ferma.ps1` spegne il server e solo i tunnel verso `localhost:5092`.
`Avvia senza installare.bat` e `Avvia online senza installare.bat` fanno lo stesso
direttamente dalla cartella. Le istruzioni per chi installa sono in `LEGGIMI.txt`.

`Lupus-Installazione/app/` è generata e non va nel repository (`.gitignore`): ricreala
con `crea-pacchetto.ps1` prima di copiare la cartella.

### Firewall di Windows

Se i telefoni in Wi-Fi non raggiungono il PC, apri la porta TCP 5092 (PowerShell da
amministratore):

```powershell
New-NetFirewallRule -DisplayName "Lupus 5092" -Direction Inbound -Protocol TCP -LocalPort 5092 -Action Allow -Profile Private
```

Con Cloudflare Tunnel la regola **non serve**: `cloudflared` si collega in uscita e
raggiunge Kestrel su `localhost`.

### Build e test

```powershell
# Build dell'intera soluzione
dotnet build Lupus.slnx

# Test del motore di gioco (36 scenari)
dotnet run --project Lupus.Core.Tests/Lupus.Core.Tests.csproj
```

## Come si gioca

1. **Crea la stanza** (`/`): imposta il numero di giocatori, la composizione dei ruoli e i
   nomi. I nomi si scrivono nei riquadri **disposti in cerchio**, uno per giocatore: è la
   disposizione dei posti al tavolo, in senso orario, e il giro del voto segue quell'ordine.
   Il server assegna subito i ruoli (mescolandoli), ma i telefoni non li vedono finché
   non avvii. Ogni riquadro ha un pulsante **👤 Umano / 🤖 AI**: se al tavolo siete in
   tre ma volete giocare in cinque, lasciate due posti all'AI. Puoi aggiungere AI anche
   dalla lobby, con **🤖 AI** sui posti liberi.
2. **Fai entrare i giocatori**: mostra il **Link pubblico** della lobby (o il link di rete
   locale se siete tutti sulla stessa Wi-Fi) e il codice a 5 lettere. Ogni giocatore tocca
   il proprio nome e reclama il posto. I posti AI nascono già occupati e non vanno reclamati.
3. **Avvia la partita** dal pannello del narratore: ogni telefono mostra il proprio ruolo;
   anche gli AI ricevono il loro, ma restano sul server.
4. **Notte**: il motore genera i passi in ordine di priorità. Il giocatore di turno sceglie
   il bersaglio dal telefono; il narratore vede lo stato e può sempre agire al posto suo.
   Se due giocatori vivi hanno lo stesso ruolo (per esempio un Copione che ha copiato la
   Veggente, o due Guardiani), si svegliano insieme, vedono un solo passo e puntano insieme
   un solo bersaglio, come fa il branco. I ruoli morti vengono chiamati lo stesso: il
   narratore legge «Simula l'azione del ruolo Veggente, che è morto…», finge di svegliarlo e
   prosegue, così nessuno capisce chi è caduto. Lo stesso vale per i vivi che quella notte non
   hanno nulla da fare, come un Imputato che nessuno ha puntato: le chiamate sono identiche
   ogni notte. Chi viene **annullato** lo legge subito sul
   telefono, prima ancora di essere chiamato, e quella notte non sceglie nulla.
5. **Alba**: eventi pubblici e caduti. Il narratore decide se rivelare ai telefoni i ruoli
   dei morti (utile per il Becchino) con l'apposito interruttore.
6. **Giorno / Voto**: il villaggio discute con il timer. Se al tavolo c'è almeno un AI,
   nella fase di giorno compare anche **la piazza**: gli AI commentano da soli, gli umani
   possono fare domande o raccontare informazioni, e gli AI decidono se fidarsi. Poi si
   vota **uno alla volta**: l'app sorteggia un vivo che comincia e un verso di rotazione, e
   chiama gli altri vivi in cerchio, passando al successivo solo quando il precedente ha
   votato. I votati compaiono in riquadri con sotto i nomi di chi li ha votati, e **tutti
   vedono i voti in diretta**. Si può votare qualunque altro vivo, anche un compagno di
   branco, ma **mai se stessi**, in nessuna votazione. In caso di pareggio si vota di nuovo
   solo tra i più votati; se resta il pareggio nessuno va al rogo. Il narratore può votare al
   posto di chi è di turno, forzare o saltare il rogo.
7. **Ballottaggio**: se il Gufo ha aggiunto candidati, si vota tra loro con un nuovo giro
   sorteggiato; anche qui un pareggio significa nessun rogo.
8. **Esecuzione**: il narratore annuncia il ruolo del condannato (se c'è) e cala la notte.
9. **Vittoria**: tutti i ruoli vengono rivelati a tutti i telefoni.

### Cosa vede ogni telefono

- Il **proprio ruolo**, la fazione e i compagni di branco (solo per i lupi).
- Solo le **proprie azioni notturne** e i relativi risultati, mostrati nella card del passo
  mentre accade. Non c'è nessun quaderno: ricordare le informazioni raccolte è compito del
  giocatore.
- Lo **stato pubblico**: vivi, morti, eventi dell'alba, candidati al ballottaggio.
- Mai i ruoli degli altri giocatori vivi.

### Doppioni: Copione e ruoli duplicati

Un **Copione** (o Copione 2) che copia un ruolo ne diventa il **doppione**: il suo ruolo
cambia all'alba e nella sua vista compare **🎭 Doppione di <nome>**, come i lupi vedono il
proprio branco. La persona copiata non lo scopre subito: se ne accorge dalla notte
successiva, quando i due si svegliano insieme e nella sua vista compare **🎭 Il tuo ruolo
ha un doppione**. Da quel momento i due agiscono con un solo passo condiviso e scelgono
insieme lo stesso bersaglio (due Guardiani proteggono la stessa persona, due Veggenti
vedono lo stesso responso, e così via). Se il Copione muore prima di quella notte, il
copiato non riceve nessun annuncio. Anche i **due Imputati** usano insieme l'unione dei
poteri copiati quella notte.

Se il ruolo copiato **non ha un potere notturno** (Contadino e simili) non c'è nessuna
veglia condivisa: il Copione sa di essere un doppione, ma il copiato non lo scopre mai,
nemmeno alla fine della partita. Il suo ruolo resta privato come prima della copia.

### Narratore AI

Di solito qualcuno deve rinunciare a giocare per narrare. Con il flag **🎙️ Narratore AI**, nella
Home o nella lobby, la partita la conduce il dispositivo e giocate tutti:

1. crea la stanza con il flag attivo e fai entrare tutti (i posti vuoti si possono dare all'AI);
2. metti il dispositivo in mezzo al tavolo, sbloccato e con il volume alto;
3. premi **Avvia la partita**. Se compare "Tocca per dare voce al narratore", tocca lo schermo.

Da lì fa tutto lui: cala la notte, sveglia i ruoli uno alla volta e aspetta che scelgano dal
telefono, racconta l'alba, apre il dibattito (5 minuti, modificabili nella lobby), chiama i voti
uno per uno e ricomincia. Sotto la voce suona piano una musica da bosco notturno,
con gufi, ululati e campane lontane.

- **Non dice più di un narratore vero.** Lo schermo non mostra mai ruoli o azioni. I ruoli morti o
  senza azioni vengono chiamati con le stesse parole e un'attesa casuale di 5 secondi, più o meno 2.
  Attivando il flag prima dell'avvio i ruoli vengono rimescolati, così chi ha creato la stanza non
  li conosce.
- **Comandi sul tavolo**: pausa, "Passate subito al voto", voto a voce per chi ha il telefono
  scarico e, dopo un minuto di attesa, "Prosegui senza aspettare".
- **Voce**: è artificiale, maschile e profonda. La genera il PC che ospita il gioco, senza internet, e
  si sente uguale con qualsiasi browser, anche se sul tavolo c'è un telefono. In "Voce, musica e suoni"
  regoli i volumi o passi a una voce del browser. Il modello è
  [Supertonic 3](https://huggingface.co/Supertone/supertonic-3) (licenza OpenRAIL-M): non sta in git,
  lo scarica `scarica-voce.ps1` (400 MB). Se manca, si usa la voce del browser.
- **Battute**: ogni momento ha più frasi, pescate a caso senza ripeterle finché non sono finite.
- **Suoni del bosco**: arrivano a caso e non dipendono dalla partita. Un gufo che canta non è un indizio.
- **Schermo**: su `localhost` o con il link `https` del tunnel resta acceso da solo. Se il tavolo usa un
  telefono o tablet su `http://<IP>`, disattiva il blocco automatico: a schermo spento la partita
  si ferma e riprende quando lo riaccendi.

### Giocatori AI

Un posto AI è affidato al server: agisce, conferma i risultati e vota al rogo come un
giocatore umano, con attese casuali di qualche secondo per non sembrare un pulsante
automatico. Non vede la partita grezza: legge la stessa vista filtrata del telefono
(`StatoGiocatoreFactory`), quindi conosce solo il proprio ruolo, i compagni di branco e i
risultati delle proprie indagini. Se il branco ha almeno un lupo umano, la scelta della
preda spetta agli umani; gli AI lupi intervengono solo in un branco tutto artificiale.
Al voto gli AI lupi di solito risparmiano i compagni, ma a volte ne votano uno per sembrare
puliti: se non lo facessero mai, il tally direbbe al villaggio chi è nel branco.

I posti AI si impostano in due modi:

- nella **Home**, con il pulsante per riga nel riquadro del nome;
- nella **lobby**, con **🤖 AI** su un posto ancora libero.

Prima di avviare puoi sempre riportare un posto AI a umano con **Rendi umano** (in Home
basta premere di nuovo il pulsante del riquadro). Dopo l'avvio i ruoli sono già distribuiti.

### La piazza: chat diurna

Se nella stanza c'è almeno un **AI ancora vivo**, durante il giorno compare la chat **La
piazza** sul telefono dei giocatori e nel pannello del narratore. Negli altri casi la chat
non c'è e si passa direttamente al voto.

- Gli AI **commentano di loro iniziativa** (al massimo due volte per turno), con frasi
  generiche, accuse, difese o piccoli bluff. Un lupo AI mente più spesso, di solito non
  attacca i compagni di branco ma ogni tanto lo fa per non essere scoperto.
- Un umano può scegliere **Tutti** per parlare alla piazza, oppure un AI dal menu **Chiedi
  a**: in quel caso il messaggio è una domanda. L'AI risponde oppure **rifiuta** con una
  motivazione, per esempio "Preferisco non espormi per ora.".
- Gli umani possono anche **raccontare informazioni** libere: se un messaggio cita un
  giocatore vivo con un'accusa o una difesa, ogni AI decide in privato se **fidarsi o
  dubitare** di chi parla (chi ha già mentito o è sospettato viene creduto meno). Le
  informazioni credute cambiano i suoi sospetti e quindi il voto; le altre restano parole.
- La chat è **pubblica**: non mostra ruoli né informazioni private. I morti e gli AI morti
  non parlano; i morti possono leggere.
- Il narratore vede la stessa piazza ma non scrive: resta il regista della serata.

## Funzionalità

- **18 ruoli** con composizione scelta dal narratore (contatori +/−) e nomi personalizzati.
- **Macchina a stati** esplicita: `NotteIntro → Notte → Alba → Giorno → Voto → Ballottaggio → Esecuzione → …`
- **Stanze in memoria** con codice a 5 lettere, posti reclamabili e token per dispositivo.
- **Azioni notturne dal telefono**, con fallback del narratore.
- **Doppioni**: il Copione che copia diventa il doppione del bersaglio; i due si svegliano
  insieme, puntano lo stesso bersaglio e si riconoscono dalla notte successiva alla copia.
- **Narratore AI** con voce e musica: conduce tutta la partita e nessuno deve rinunciare a giocare.
- **Giocatori AI** che giocano come persone: scelgono di notte, confermano i risultati e
  votano al rogo, con memoria privata delle proprie indagini.
- **Chat diurna "La piazza"**: gli AI commentano e bluffano, gli umani fanno domande o
  passano informazioni, gli AI rispondono, si rifiutano o decidono se fidarsi.
- **Voto a giro in tempo reale** per rogo e ballottaggio, con partenza e verso sorteggiati,
  riquadri dei votati e gestione dei pareggi
  (secondo voto tra i più votati, altrimenti nessuno al rogo).
- **Rigioca**: a fine partita riapre la creazione con le stesse persone nello stesso ordine, gli
  stessi ruoli e lo stesso narratore. Basta "Crea la stanza" e dare a tutti il link nuovo.
- **Diario di gioco** filtrabile, con eventi riservati al narratore.
- **Timer** configurabile per discussione e voto, con beep a fine tempo.
- **Rivelazioni controllate**: ruoli dei caduti e del condannato solo quando decide il narratore.
- **Export/import JSON** della partita e **ripresa** delle sessioni dal browser.
- **Villaggio illustrato** a fumetti, di giorno e di notte, con un ritratto per ogni ruolo;
  responsive, pensato prima per il telefono.

## Struttura

```
Lupus.slnx
├── Lupus/              # vecchia app console (riferimento storico, invariata)
├── Lupus.Core/         # motore di gioco puro e serializzabile
├── Lupus.Core.Tests/   # harness console con 36 scenari di regole
└── Lupus.Web/          # Blazor Server, UI italiana, stanze multiplayer
```

Il motore (`Lupus.Core`) non conosce Blazor, JavaScript, localStorage o HTTP. Le stanze
(`Lupus.Web/Services/StanzeService.cs`) usano i circuiti Blazor Server per notificare in
tempo reale tutti i dispositivi collegati. I giocatori AI
(`Lupus.Web/Services/GiocatoriAi.cs`) sono un `BackgroundService` che ogni secondo fa
muovere i posti artificiali usando le stesse API dei telefoni.

## Persistenza e limiti

- Le stanze vivono **in memoria** sul server: un riavvio le cancella. Esporta il JSON prima
  di spegnere se vuoi conservare la partita.
- Le stanze inattive vengono rimosse dopo 24 ore.
- Il browser ricorda host e giocatore in `localStorage` (`lupus.sessioni.v1`), così puoi
  riprendere dalla home. Un browser = una sessione giocatore per stanza.
- Il timer non conserva i secondi rimanenti tra un reload: riparte dalla durata configurata.
- L'import di un JSON non conserva i posti AI: la stanza importata nasce con tutti i posti
  liberi, da riassegnare dalla lobby.
- Non c'è autenticazione oltre ai token: chi ha il link può reclamare un posto libero. Con
  il tunnel il link è raggiungibile da Internet, quindi trattalo come un segreto della
  serata, non pubblicarlo e chiudi la stanza a fine partita.

## Documentazione

- `AGENTS.md` — contesto completo del progetto: architettura, regole, correzioni rispetto
  alla versione console, convenzioni e flusso multiplayer.
- `Lupus.Core.Tests/Program.cs` — scenari di regole verificabili.
