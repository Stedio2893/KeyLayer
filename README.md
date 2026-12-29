# KeyLayer

Rimappatura dei tasti "a layer" per Windows, in stile Vim. Programma **portable**: un solo `KeyLayer.exe` (circa 60 KB), nessuna installazione e niente runtime da scaricare (usa .NET Framework 4.x, già incluso in Windows 10/11).

## Uso

1. Copia `dist\KeyLayer.exe` in una cartella qualsiasi (anche una chiavetta USB) e avvialo.
2. Resta in esecuzione in background, con un'icona nell'area di notifica.
3. Attiva il layer con **Shift destro**: compare l'overlay con la tastiera, con i tasti rimappati in **giallo**.
4. Se vuoi, imposta un **secondo tasto** che attiva un altro profilo (vedi [Due tasti, due layer](#due-tasti-due-layer)).

### Modalità di attivazione (Impostazioni → Opzioni, accanto a ciascun tasto)

| Modalità | Come funziona |
|---|---|
| **Doppio tocco** (predefinita) | Due tocchi rapidi di Shift destro accendono il layer, altri due lo spengono. Shift destro continua a funzionare normalmente per le maiuscole. |
| **Tieni premuto** | Il layer è attivo solo finché tieni premuto Shift destro. L'overlay compare dopo circa 0,2 s, quindi non lampeggia per una pressione breve. Con i [tasti non rimappati bloccati](#tasti-non-rimappati) (predefinito) Shift destro non scrive le maiuscole: usa lo Shift sinistro. Se invece togli il blocco, il **primo** tasto che premi decide: se è rimappato (es. J) vale il layer, altrimenti Shift destro fa lo Shift normale (maiuscole). Shift destro + clic resta sempre uno Shift+clic normale. |
| **Tocco singolo** | Un tocco accende, un altro spegne. |

Un "tocco" vale solo se Shift destro viene premuto **da solo**: Shift+tasto e Shift+clic non contano. L'intervallo del doppio tocco si regola nel file ini (`DoubleTapMs`, predefinito 400 ms).

### Due tasti, due layer

In Impostazioni → Opzioni ci sono due tasti di attivazione, ognuno con la sua modalità e il **suo profilo**:

| Riga | Esempio | Effetto |
|---|---|---|
| **Layer 1** – tasto, modalità, profilo | Invio · tieni premuto · ProfWASD | finché tieni premuto Invio è attivo ProfWASD |
| **Layer 2** – tasto, modalità, profilo | Bloc Maiusc · tieni premuto · Personale | finché tieni premuto Bloc Maiusc è attivo Personale |

- Il layer 2 è facoltativo: con il tasto **«Nessuno»** è spento (predefinito).
- Ogni tasto attiva sempre il suo profilo, qualunque sia il profilo che stai modificando nelle Impostazioni: non serve più cambiare profilo per passare da un layer all'altro.
- I due layer non sono mai attivi insieme. Se entrambi sono in modalità «tieni premuto», mentre tieni un tasto l'altro è un tasto non rimappato (quindi bloccato, se il blocco è attivo). Negli altri casi il tasto dell'altro layer passa a quel profilo: con doppio tocco o tocco singolo ci resti finché non lo spegni, con «tieni premuto» al rilascio torni al layer di prima.
- Come tasto puoi scegliere Shift destro, Ctrl destro, Bloc Maiusc, Menu, Bloc Scorr, Pausa, Ins, **F1–F24**, oppure **«Altro tasto…»** e premere quello che vuoi (per esempio Invio).
- I tasti che non sono modificatori (Invio, F1–F24, Bloc Maiusc, Ins…) **mantengono la loro funzione**: un tocco singolo che non completa il gesto viene ripetuto normalmente. Nel doppio tocco arriva con un ritardo di circa 0,4 s; nel «tieni premuto» arriva se lo rilasci subito senza premere altro. Se premi un altro tasto insieme, si comporta come un tasto normale.
- Molti portatili hanno i tasti F «invertiti» (volume, luminosità…): in quel caso F9 si ottiene con **Fn+F9**, oppure attivando il blocco Fn.
- Un tasto di attivazione non si può rimappare: se lo scegli mentre è rimappato in qualche profilo, KeyLayer ti avvisa prima di togliere quelle rimappature.
- Dal menu dell'icona → **Profilo** puoi cambiare al volo il profilo di ciascun tasto.

**Dalle versioni precedenti:** al primo avvio il layer 1 attiva il profilo che era selezionato, e il primo «Tasto proprio» di un profilo diventa il layer 2. Gli eventuali altri tasti propri restano attivi e si modificano solo nel file ini (`@Key`, `@Mode`).

### Tasti non rimappati

Con il layer attivo, i tasti che **non** sono rimappati sono **bloccati**: non arrivano ai programmi e il layer resta attivo, così una lettera premuta per sbaglio non scrive nulla. Nell'overlay il tasto bloccato diventa **rosso** finché lo tieni premuto (anche un tocco rapido resta rosso per circa mezzo secondo).

- **Shift, Ctrl, Alt e Win** funzionano sempre, così le combinazioni con i tasti rimappati restano valide (Shift + J = Shift + ←). I tasti non rimappati sono bloccati anche in combinazione: per esempio Ctrl+C con il layer attivo non copia.
- I tasti di attivazione funzionano sempre.
- Un tasto già premuto prima di attivare il layer non viene interrotto.
- Si può tornare al comportamento precedente (i tasti non rimappati funzionano normalmente) togliendo la spunta in Impostazioni → Opzioni → «Con il layer attivo blocca i tasti non rimappati», oppure con `BlockUnmapped=0` nel file ini.

### LED di Bloc Maiusc

Sul tasto Bloc Maiusc dell'overlay c'è un piccolo **LED**, come su una tastiera vera: è **verde** se Bloc Maiusc era attivo nel momento in cui hai acceso il layer, scuro se era spento. Così, quando spegni il layer, sai già se scriverai in maiuscolo.

### Posizione dell'overlay

Con **Automatica** (predefinita) l'overlay compare sul monitor dove si trova il puntatore del mouse, lontano da esso:
- puntatore nel terzo **basso** dello schermo → overlay **in alto**;
- puntatore nel terzo **alto** → overlay **in basso**;
- puntatore nella **fascia centrale** → overlay **a destra**, oppure a sinistra se il puntatore è già vicino al bordo destro.

Se mentre è visibile ci passi sopra col mouse, o passi su un altro monitor, l'overlay si sposta. Sono disponibili anche posizioni fisse, compreso il centro di ciascun lato dello schermo (sopra, sotto, a destra, a sinistra).

**Tastiera disegnata:** in Impostazioni → Opzioni → «Tastiera disegnata» (o `KeyboardType` nel file ini) scegli come appare la tastiera, nell'overlay e nelle impostazioni:

| Scelta | Forma | Scritte sui tasti |
|---|---|---|
| **Automatica** (predefinita) | ANSI se Windows usa il layout Inglese (Stati Uniti), altrimenti ISO | quelle del layout di Windows in uso |
| Italiana · Inglese UK · Tedesca · Francese · Spagnola | ISO (Invio a L, tasto `<` accanto allo Shift sinistro) | quelle stampate sulla tastiera di quel paese |
| Inglese US | ANSI (Invio largo, Shift sinistro lungo, `\` sopra l'Invio) | quelle della tastiera americana |
| ISO · ANSI | la forma scelta | quelle del layout di Windows in uso |

Cambia solo il disegno: i tasti rimappati restano i tasti fisici, qualunque scritta abbiano.

**Spostarlo al volo:** assegna a un tasto la destinazione **«Sposta l'overlay»** (`MoveOverlay` nel file ini, es. `P=MoveOverlay`). Con il layer attivo, ogni pressione porta l'overlay al centro del lato successivo dello schermo, in senso orario: **sopra → destra → sotto → sinistra → sopra**. La prima pressione parte dal lato più vicino a dove si trova l'overlay in quel momento. La posizione scelta viene salvata, come se l'avessi impostata nelle Impostazioni.

### Mouse più lento con il layer attivo

Finché il layer è attivo, il puntatore si muove più lentamente, come se il mouse avesse meno DPI: utile per i movimenti di precisione mentre usi i tasti del layer. Per impostazione predefinita è più lento del **50%**. Si regola in Impostazioni → Opzioni → «Mouse con layer attivo» (0 = velocità normale), oppure con `MouseSlowdown` nel file ini.

- Le impostazioni del mouse di Windows non vengono toccate: quando il layer si spegne, il puntatore torna subito alla velocità normale.
- Penne e touch non vengono rallentati, e nemmeno il controllo remoto o i movimenti simulati da altri programmi. Le tavolette grafiche in modalità «mouse» (per esempio Wacom con alcuni driver) potrebbero invece essere rallentate: se succede, metti il valore a 0.
- I giochi che leggono il mouse direttamente (raw input) non sono influenzati.
- **Trackpad e modalità «tieni premuto»:** molti trackpad (per esempio Synaptics) si bloccano da soli mentre si tiene premuto un tasto, per evitare tocchi accidentali mentre si scrive. Con un tasto di attivazione «tieni premuto» il trackpad può quindi restare fermo finché il layer è attivo: non dipende da KeyLayer. Usa il **doppio tocco**, oppure riduci o disattiva il blocco durante la digitazione nelle impostazioni del trackpad.
- Se il puntatore non segue il rallentamento, KeyLayer lo disattiva da solo e avvisa con una notifica: il mouse non resta mai bloccato.

### Desktop virtuali

L'overlay compare sempre sul desktop virtuale su cui stai lavorando, e se cambi desktop con il layer attivo ti segue. Anche la finestra delle impostazioni si riapre sul desktop corrente, invece di riportarti su quello dove l'avevi lasciata.

### Tasti permanenti

Finché KeyLayer è in esecuzione vengono disattivati i **Tasti permanenti** e la loro scorciatoia (5 volte Shift), oltre alla scorciatoia di **Filtro tasti** (tenere premuto Shift destro per 8 secondi, che in modalità "tieni premuto" potrebbe scattare). La modifica vale solo per la sessione corrente e all'uscita vengono ripristinate le impostazioni originali. Si può disattivare questa funzione dalle Impostazioni.

## Profili

Le rimappature sono raccolte in **profili**. Ogni tasto di attivazione (layer 1 e layer 2) attiva il suo profilo: si sceglie in Impostazioni → Opzioni o dal menu dell'icona → **Profilo**. L'overlay mostra il nome del profilo attivo.

Il profilo **Personale** (predefinito) contiene:

| Tasto | Diventa |
|---|---|
| I / J / K / L | ↑ / ← / ↓ / → |
| U / O | Pagina su / Pagina giù |
| N / M | Inizio (Home) / Fine (End) |

Funzionano anche le combinazioni: Shift + J = Shift + ← (selezione), Ctrl + J = Ctrl + ←, Shift + M = seleziona fino a fine riga.

### Profili pronti

Da Impostazioni → **«Carica profilo pronto ▾»**:

- **Vim**: per prendere confidenza con i comandi di Vim usandoli ovunque in Windows (vedi sotto);
- **Navigazione IJKL**: la mappatura del profilo Personale.

Un profilo pronto si aggiunge ai tuoi senza toccarli. Se lo ricarichi, puoi ripristinarlo alla versione originale oppure solo attivarlo così com'è. Puoi anche modificarlo come qualsiasi altro profilo.

### Profilo Vim

Il layer fa da *normal mode* e la scrittura normale da *insert mode*. I comandi sono adattati, dove possibile, ai tasti di modifica di Windows:

| Vim | Effetto in KeyLayer |
|---|---|
| `h` `j` `k` `l` | ← ↓ ↑ → |
| `w` / `e` / `b` | parola successiva / successiva / precedente (Ctrl+→ / Ctrl+←) |
| `0` / `$` (Shift+4) | inizio / fine riga |
| `g` (gg) / `G` | inizio / fine documento |
| Ctrl+`f` Ctrl+`d` / Ctrl+`b` Ctrl+`u` | pagina giù / pagina su |
| `x` / `X` | cancella carattere avanti (Canc) / indietro (Backspace) |
| `u` / Ctrl+`r` | annulla (Ctrl+Z) / ripeti (Ctrl+Y) |
| `d` (dd) / `D` | taglia la riga / cancella fino a fine riga |
| `y` (yy) | copia la riga |
| `p` / `P` | incolla sotto / sopra la riga corrente |
| `V` | seleziona la riga |
| `/` (Shift+7) · `n` · `N` | cerca (Ctrl+F) · successivo (F3) · precedente (Shift+F3) |
| `i` · `a` · `I` · `A` · `o` · `O` · `C` | escono dal layer, come se entrassi in insert mode, dopo aver spostato il cursore o aperto una riga dove serve |

Per tornare in "normal mode" riattiva il layer (doppio tocco di Shift destro). Tenendo premuto **Shift** o **Ctrl** con il layer attivo, l'overlay mostra cosa fanno i tasti con quel modificatore. Comandi composti (`dw`, `ci"`, conteggi come `3j`), registri e modalità visuale non sono riproducibili con un singolo tasto e non sono inclusi.

Le scorciatoie dipendono dall'applicazione: Ctrl+F e F3 funzionano nella maggior parte degli editor e dei browser, ma non dappertutto.

## Impostazioni

Fai clic sull'icona nella barra delle applicazioni (oppure riavvia l'exe mentre è già in esecuzione):

- **Profilo**: scegli il profilo da modificare, caricane uno pronto, oppure creane uno nuovo, rinominalo, eliminalo o svuotalo. Quale profilo attiva ciascun tasto si sceglie nelle Opzioni (Layer 1 e Layer 2);
- clicca un tasto sulla tastiera disegnata, oppure usa **«Premi un tasto…»**;
- scegli la variante: **da solo**, **con Shift** o **con Ctrl**. Per esempio `G` e `Shift+G` possono fare cose diverse. Con la variante selezionata, la tastiera mostra le mappature di quella variante;
- scegli dal menu a tendina «Diventa» in cosa trasformarlo (frecce, Home/Fine, PagSu/PagGiù, Canc, Esc, tasti multimediali, lettere, F1-F24, «Esci dal layer», …) e, se vuoi, aggiungi i modificatori Ctrl/Shift/Alt/Win (es. `Y` → `Ctrl+←` per saltare di una parola);
- **oppure** scrivi una **sequenza** di tasti separati da virgole, per esempio `End, Enter` o `Home, Shift+Down, Ctrl+X`. `LayerOff` spegne il layer in quel punto, `MoveOverlay` sposta l'overlay sul lato successivo;
- facoltativo: un'**etichetta** breve da mostrare sul tasto nell'overlay (es. «undo»);
- premi **Assegna**. «Nessuno» disattiva il tasto mentre il layer è attivo;
- opzioni: tasto, modalità e profilo del layer 1 e del layer 2, posizione, opacità e dimensione dell'overlay, avvio con Windows.

La finestra si può ridimensionare e massimizzare: la tastiera disegnata segue la larghezza, l'elenco delle rimappature usa l'altezza in più e, se la finestra è abbastanza larga, le Opzioni si spostano accanto alla tastiera. Se è più piccola del contenuto, compaiono le barre di scorrimento.

Il titolo della finestra mostra la versione di KeyLayer. Le modifiche si salvano subito in `KeyLayer.ini`, accanto all'exe. Il file è di testo e si può modificare anche a mano (con l'app chiusa):

```ini
[Settings]
Profile=Personale
ToggleKey=Enter
ActivationMode=Hold
ToggleProfile=Vim
ToggleKey2=CapsLock
ActivationMode2=Hold
ToggleProfile2=Personale
DoubleTapMs=400
DisableStickyKeys=1
MouseSlowdown=50
BlockUnmapped=1
KeyboardType=Auto
Opacity=90
Scale=100
Position=Auto

[Profile:Personale]
I=Up
J=Left
K=Down
L=Right
U=PageUp
O=PageDown
N=Home
M=End
Y=Ctrl+Left

[Profile:Vim]
G=Ctrl+Home | doc↑
Shift+G=Ctrl+End | doc↓
D=Home, Shift+Down, Ctrl+X | taglia
O=End, Enter, LayerOff | riga↓
```

Sintassi di una riga: `Tasto=Destinazione | etichetta`. Il tasto può avere il prefisso `Shift+` o `Ctrl+` (variante). La destinazione è un tasto con eventuali modificatori, oppure una sequenza separata da virgole. `Profile` è il profilo aperto nelle Impostazioni. `ToggleKey`, `ActivationMode` e `ToggleProfile` sono tasto, modalità (`Hold`, `DoubleTap` o `SingleTap`) e profilo del layer 1; `ToggleKey2`, `ActivationMode2` e `ToggleProfile2` quelli del layer 2 (`ToggleKey2=None` per non usarlo). In una sezione di profilo, `@Key` e `@Mode` aggiungono un altro tasto che attiva direttamente quel profilo. I file creati con le versioni precedenti, con la sezione `[Remap]`, vengono letti come profilo «Personale».

## Note

- **Portabilità:** tutto resta nella cartella dell'exe. L'unica eccezione è l'opzione "Avvia con Windows" (disattivata di default), che aggiunge una voce nel registro utente `HKCU\...\Run`; togliendo la spunta la voce viene rimossa. Se sposti la cartella, al primo avvio la voce viene aggiornata al nuovo percorso. Una seconda copia avviata da un'altra cartella (per esempio da una chiavetta USB) non tocca la voce, finché l'exe registrato esiste.
- **Finestre come amministratore:** per una regola di sicurezza di Windows (UIPI), un programma non elevato non può intercettare i tasti delle finestre aperte come amministratore. Per rimappare anche lì, avvia KeyLayer come amministratore.
- **Menu dell'icona:** Impostazioni, attiva/disattiva il layer 1, *Profilo* (cambio rapido del profilo di ogni tasto), *Sospendi* (disattiva KeyLayer senza chiuderlo), apri cartella, esci.
- **Da riga di comando:** `KeyLayer.exe` con l'app già aperta apre le impostazioni; `KeyLayer.exe /exit` la chiude in modo pulito, ripristinando anche i Tasti permanenti; `/silent` la avvia senza notifica.

## Compilare

Lancia `build.bat`: usa il compilatore C# già presente in Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) e genera `dist\KeyLayer.exe`.

```
src\RemapEngine.cs       hook tastiera/mouse (thread dedicato), modalità di attivazione, SendInput
src\SystemIntegration.cs desktop virtuali (IVirtualDesktopManager), Tasti permanenti / Filtro tasti
src\OverlayForm.cs       overlay trasparente, sempre in primo piano, che lascia passare i clic + tastiera cliccabile
src\KeyboardRenderer.cs  disegno della tastiera (condiviso tra overlay e impostazioni)
src\SettingsForm.cs      finestra delle impostazioni
src\TrayApp.cs           avvio, istanza singola, icona di notifica
src\AppConfig.cs         lettura/scrittura del file ini e avvio automatico
src\Layout.cs            layout ISO; le etichette seguono il layout di tastiera attivo
src\KeyNames.cs          nomi ed etichette dei tasti, mappature
```
