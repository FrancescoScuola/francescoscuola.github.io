using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ClientTCP
{
    /// <summary>
    /// Client TCP di prova.
    /// Usa due thread sullo stesso socket: il principale SCRIVE (legge da tastiera),
    /// un thread secondario LEGGE le risposte del server.
    /// Una lettura + una scrittura contemporanee sono lo scenario supportato
    /// da NetworkStream: non servono lock.
    /// </summary>
    class Program
    {
        const string HOST = "127.0.0.1";
        const int PORTA = 5000;

        static void Main()
        {
            try
            {
                using (TcpClient client = new TcpClient(HOST, PORTA))
                using (NetworkStream stream = client.GetStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                using (StreamWriter writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
                {
                    Console.WriteLine("Connesso a " + HOST + ":" + PORTA + ". Scrivi QUIT per uscire.");

                    // Thread di ricezione: resta bloccato su ReadLine().
                    Thread ricezione = new Thread(() =>
                    {
                        try
                        {
                            string risposta;
                            while ((risposta = reader.ReadLine()) != null)
                            {
                                Console.WriteLine("< " + risposta);
                            }
                        }
                        catch (IOException) { /* socket chiuso: uscita normale */ }
                        Console.WriteLine("(connessione chiusa dal server)");
                    });
                    ricezione.IsBackground = true;
                    ricezione.Start();

                    // Thread principale: invio.
                    string riga;
                    while ((riga = Console.ReadLine()) != null)
                    {
                        writer.WriteLine(riga);
                        if (riga.Trim().ToUpper() == "QUIT") break;
                    }
                }
            }
            catch (SocketException ex)
            {
                Console.WriteLine("Impossibile connettersi: " + ex.Message);
            }

            Console.WriteLine("Client terminato.");
        }
    }
}
