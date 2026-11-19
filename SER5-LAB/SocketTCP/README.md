# SocketTCP - Server multi-thread

Esempio didattico di comunicazione client/server su TCP in C# (.NET 8).

## Architettura

- **ServerTCP** - il thread principale esegue `AcceptTcpClient()` in un ciclo infinito
  e, per ogni connessione accettata, avvia un **thread dedicato** che gestisce quel
  client fino alla disconnessione. Il thread principale non fa altro: torna subito
  in ascolto.
- **ClientTCP** - due thread sullo stesso socket: il principale invia quanto digitato
  da tastiera, il secondario riceve e stampa le risposte.

## Protocollo

Messaggi testuali terminati da `\n` (`StreamWriter.WriteLine` / `StreamReader.ReadLine`).
Il delimitatore e' necessario perche' TCP e' un flusso di byte: senza di esso due
messaggi consecutivi possono arrivare uniti in una sola lettura.

Comandi riconosciuti dal server:

| Comando | Effetto |
|---------|---------|
| `LIST`  | numero di client attualmente connessi |
| `QUIT`  | chiude la connessione |
| altro   | echo al mittente + broadcast agli altri client |

## Punti di sincronizzazione

1. **Lista dei client** (`_clients`) - condivisa fra tutti i thread: ogni accesso e'
   dentro `lock (_lockClients)`. Nel broadcast la lista viene copiata sotto lock e
   l'invio avviene fuori, per non bloccare gli altri thread.
2. **Scrittura sul socket** (`ClientConnesso.Invia`) - su uno stesso socket possono
   scrivere il thread del client e i thread che fanno broadcast: il `lock` garantisce
   che ogni messaggio sia scritto tutto intero. `NetworkStream` tollera una lettura e
   una scrittura concorrenti, **non** due scritture.
3. **Contatore ID** - `Interlocked.Increment` per un incremento atomico senza lock.

## Esecuzione

```
cd ServerTCP && dotnet run
```
poi, in uno o piu' altri terminali:
```
cd ClientTCP && dotnet run
```

## Esercizi proposti

1. Aggiungere il comando `NICK <nome>` per associare un nome al client e usarlo nel broadcast.
2. Limitare a N il numero di client contemporanei, rifiutando gli altri con un messaggio.
3. Registrare su file le connessioni (data/ora, IP, durata): attenzione, il file e' una
   risorsa condivisa fra i thread.
4. Riscrivere il server con `async`/`await` e `Task` al posto dei `Thread` e confrontare
   il consumo di risorse con 100 client simulati.
