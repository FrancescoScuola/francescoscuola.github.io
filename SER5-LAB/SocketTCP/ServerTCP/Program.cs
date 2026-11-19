using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ServerTCP
{
    /// <summary>
    /// Server TCP multi-client.
    /// Il thread principale resta in ascolto e, per ogni connessione accettata,
    /// crea un nuovo thread che gestisce quel singolo client.
    /// </summary>
    class Program
    {
        const int PORTA = 5000;

        // Elenco dei client connessi: condiviso fra tutti i thread -> va protetto.
        static readonly List<ClientConnesso> _clients = new List<ClientConnesso>();
        static readonly object _lockClients = new object();

        // Contatore progressivo degli ID: Interlocked lo incrementa in modo atomico.
        static int _ultimoId = 0;

        static void Main()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, PORTA);
            listener.Start();
            Console.WriteLine("Server in ascolto sulla porta " + PORTA + " (CTRL+C per terminare)");

            // ----- CICLO DI ASCOLTO: gira solo sul thread principale -----
            while (true)
            {
                // AcceptTcpClient() e' BLOCCANTE: il thread principale si ferma qui
                // finche' non arriva una richiesta di connessione.
                TcpClient socketClient = listener.AcceptTcpClient();

                int id = Interlocked.Increment(ref _ultimoId);
                ClientConnesso cc = new ClientConnesso(id, socketClient);

                lock (_lockClients)
                {
                    _clients.Add(cc);
                }

                // Un thread dedicato per questo client. IsBackground = true cosi'
                // non impedisce la chiusura del processo.
                Thread worker = new Thread(() => GestisciClient(cc));
                worker.IsBackground = true;
                worker.Name = "Client-" + id;
                worker.Start();

                // Il thread principale torna subito in attesa del prossimo client.
            }
        }

        /// <summary>Codice eseguito da ogni thread figlio, uno per client.</summary>
        static void GestisciClient(ClientConnesso cc)
        {
            Console.WriteLine("[" + cc.Id + "] connesso da " + cc.Socket.Client.RemoteEndPoint);

            try
            {
                string riga;
                // ReadLine() si blocca finche' non arriva una riga completa (terminata da \n):
                // e' il modo piu' semplice di gestire il framing dei messaggi su TCP.
                while ((riga = cc.Reader.ReadLine()) != null)
                {
                    Console.WriteLine("[" + cc.Id + "] -> " + riga);

                    if (riga.Trim().ToUpper() == "QUIT")
                    {
                        cc.Invia("Arrivederci.");
                        break;
                    }

                    if (riga.Trim().ToUpper() == "LIST")
                    {
                        cc.Invia("Client connessi: " + ContaClients());
                        continue;
                    }

                    // Esempio di messaggio inviato a TUTTI i client:
                    // qui due thread diversi scrivono su socket diversi, ma la lista
                    // condivisa va comunque attraversata sotto lock.
                    Broadcast("[" + cc.Id + "] dice: " + riga, cc.Id);

                    cc.Invia("ECHO: " + riga);
                }
            }
            catch (IOException ex)
            {
                // Tipico quando il client chiude bruscamente la connessione.
                Console.WriteLine("[" + cc.Id + "] errore di rete: " + ex.Message);
            }
            finally
            {
                lock (_lockClients)
                {
                    _clients.Remove(cc);
                }
                cc.Chiudi();
                Console.WriteLine("[" + cc.Id + "] disconnesso");
            }
        }

        static int ContaClients()
        {
            lock (_lockClients)
            {
                return _clients.Count;
            }
        }

        /// <summary>Invia un messaggio a tutti i client tranne il mittente.</summary>
        static void Broadcast(string messaggio, int idMittente)
        {
            // Copia la lista sotto lock e invia FUORI dal lock:
            // cosi' una scrittura lenta su un socket non blocca gli altri thread.
            ClientConnesso[] destinatari;
            lock (_lockClients)
            {
                destinatari = _clients.ToArray();
            }

            foreach (ClientConnesso c in destinatari)
            {
                if (c.Id == idMittente) continue;
                try { c.Invia(messaggio); }
                catch (IOException) { /* il client sta chiudendo: lo rimuovera' il suo thread */ }
                catch (ObjectDisposedException) { /* socket gia' chiuso da un altro thread */ }
            }
        }
    }

    /// <summary>Rappresenta un client connesso e incapsula l'invio thread-safe.</summary>
    class ClientConnesso
    {
        public int Id { get; }
        public TcpClient Socket { get; }
        public StreamReader Reader { get; }

        private readonly StreamWriter _writer;
        private readonly object _lockInvio = new object();

        public ClientConnesso(int id, TcpClient socket)
        {
            Id = id;
            Socket = socket;
            NetworkStream stream = socket.GetStream();
            Reader = new StreamReader(stream, Encoding.UTF8);
            _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
        }

        /// <summary>
        /// Sullo stesso socket possono scrivere piu' thread (il thread del client
        /// stesso e quelli che fanno broadcast): il lock garantisce che un messaggio
        /// venga scritto tutto intero, senza interlacciarsi con un altro.
        /// </summary>
        public void Invia(string messaggio)
        {
            lock (_lockInvio)
            {
                _writer.WriteLine(messaggio);
            }
        }

        public void Chiudi()
        {
            try { Socket.Close(); } catch { }
        }
    }
}
