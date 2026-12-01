using Common.Domen;
using Common.Komunikacija;
using DatabaseBroker.Instrumentation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Server
{
    public class ClientHandler
    {
        private readonly Socket clientSocket;
        private readonly JsonNetworkSerializer serializer;
        private readonly int clientId;
        private readonly ServerInstrumentation? instrumentation;

        public event Action<ClientHandler>? Disconnected;

        public ClientHandler(Socket socket, int clientId, ServerInstrumentation? instrumentation)
        {
            this.clientSocket = socket;
            this.clientId = clientId;
            this.instrumentation = instrumentation;
            serializer = new JsonNetworkSerializer(socket);
        }

        public void Handle()
        {
            try
            {
                while (true)
                {
                    HandleRequest(serializer.ReceiveLine());
                }
            }
            catch (SocketException ex)
            {
                Debug.WriteLine("Komunikacija sa klijentom je prekinuta");
                Debug.WriteLine(">>>SOCKET>>> " + ex.Message);
            }
            catch (IOException ex)
            {
                Debug.WriteLine("Komunikacija sa klijentom je prekinuta");
                Debug.WriteLine(">>>IO>>> " + ex.Message);
            }
            finally
            {
                Stop();
                Disconnected?.Invoke(this);
            }
        }

        private void HandleRequest(string requestLine)
        {
            RequestTiming? timing = instrumentation == null ? null : RequestTiming.Begin();
            int requestSize = timing == null ? 0 : Encoding.UTF8.GetByteCount(requestLine);
            Operacija? operation = null;
            string responseLine = "";
            bool success = false;

            try
            {
                Zahtev zahtev = DeserializeRequest(requestLine);
                operation = zahtev.Operacija;

                Odgovor odgovor = ProcessRequest(zahtev);
                bool processed = odgovor.Uspesno;

                responseLine = SerializeResponse(odgovor);
                SendResponse(responseLine);
                success = processed;
            }
            finally
            {
                if (timing != null)
                {
                    timing.End();

                    if (operation != null)
                    {
                        instrumentation!.Record(RequestRow.Create(timing, clientId, operation.Value, success,
                            requestSize, Encoding.UTF8.GetByteCount(responseLine)));
                    }
                }
            }
        }

        private Zahtev DeserializeRequest(string requestLine)
        {
            using var timer = RequestTiming.Measure(RequestPhase.Deserialization);
            return serializer.Deserialize<Zahtev>(requestLine);
        }

        private T? ReadType<T>(object? data) where T : class
        {
            using var timer = RequestTiming.Measure(RequestPhase.Deserialization);
            return serializer.ReadType<T>(data);
        }

        private string SerializeResponse(Odgovor odgovor)
        {
            using var timer = RequestTiming.Measure(RequestPhase.Serialization);
            return serializer.Serialize(odgovor);
        }

        private void SendResponse(string responseLine)
        {
            using var timer = RequestTiming.Measure(RequestPhase.Sending);
            serializer.SendLine(responseLine);
        }

        private Odgovor ProcessRequest(Zahtev zahtev)
        {
            try
            {
                switch (zahtev.Operacija)
                {
                    case Operacija.PrijaviBroker:
                        Broker broker = ReadType<Broker>(zahtev.Objekat)!;
                        return Odgovor.Uspeh(Kontroler.Instance.PrijaviBroker(broker));

                    #region KategorijaDogadjaja
                    case Operacija.UbaciKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.UbaciKategorijaDogadjaja(ReadType<KategorijaDogadjaja>(zahtev.Objekat)!));

                    case Operacija.PromeniKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniKategorijaDogadjaja(ReadType<KategorijaDogadjaja>(zahtev.Objekat)!));

                    case Operacija.PretraziKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziKategorijaDogadjaja(ReadType<KategorijaDogadjaja>(zahtev.Objekat)!));

                    case Operacija.ObrisiKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.ObrisiKategorijaDogadjaja(ReadType<KategorijaDogadjaja>(zahtev.Objekat)!));

                    case Operacija.VratiListuKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuKategorijaDogadjaja(ReadType<KategorijaDogadjaja>(zahtev.Objekat)!));

                    case Operacija.VratiListuSviKategorijaDogadjaja:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuSviKategorijaDogadjaja());
                    #endregion

                    #region Dogadjaj
                    case Operacija.UbaciDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.UbaciDogadjaj(
                            ReadType<Dogadjaj>(zahtev.Objekat)!));

                    case Operacija.PromeniDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniDogadjaj(
                            ReadType<Dogadjaj>(zahtev.Objekat)!));

                    case Operacija.PretraziDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziDogadjaj(
                            ReadType<Dogadjaj>(zahtev.Objekat)!));

                    case Operacija.ObrisiDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.ObrisiDogadjaj(
                            ReadType<Dogadjaj>(zahtev.Objekat)!));

                    case Operacija.VratiListuDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuDogadjaj(
                            ReadType<Dogadjaj>(zahtev.Objekat)!));

                    case Operacija.VratiListuSviDogadjaj:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuSviDogadjaj());
                    #endregion

                    #region Broker
                    case Operacija.KreirajBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.KreirajBroker(
                            ReadType<Broker>(zahtev.Objekat)!));

                    case Operacija.PromeniBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniBroker(
                            ReadType<Broker>(zahtev.Objekat)!));

                    case Operacija.PretraziBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziBroker(
                            ReadType<Broker>(zahtev.Objekat)!));

                    case Operacija.ObrisiBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.ObrisiBroker(
                            ReadType<Broker>(zahtev.Objekat)!));

                    case Operacija.VratiListuBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuBroker(
                            ReadType<Broker>(zahtev.Objekat)!));

                    case Operacija.VratiListuSviBroker:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuSviBroker());
                    #endregion

                    #region Konsignator
                    case Operacija.KreirajKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.KreirajKonsignator(
                            ReadType<Konsignator>(zahtev.Objekat)!));

                    case Operacija.PromeniKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniKonsignator(
                            ReadType<Konsignator>(zahtev.Objekat)!));

                    case Operacija.PretraziKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziKonsignator(
                            ReadType<Konsignator>(zahtev.Objekat)!));

                    case Operacija.ObrisiKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.ObrisiKonsignator(
                            ReadType<Konsignator>(zahtev.Objekat)!));

                    case Operacija.VratiListuKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuKonsignator(
                            ReadType<Konsignator>(zahtev.Objekat)!));

                    case Operacija.VratiListuSviKonsignator:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuSviKonsignator());
                    #endregion

                    #region Karta
                    case Operacija.KreirajKarta:
                        return Odgovor.Uspeh(Kontroler.Instance.KreirajKarta(ReadType<Karta>(zahtev.Objekat)!));

                    case Operacija.PromeniKarta:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniKarta(ReadType<Karta>(zahtev.Objekat)!));

                    case Operacija.PretraziKarta:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziKarta(ReadType<Karta>(zahtev.Objekat)!));

                    case Operacija.VratiListuKarta:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuKarta(ReadType<Karta>(zahtev.Objekat)!));

                    case Operacija.VratiListuSviKarta:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuSviKarta());
                    #endregion

                    #region Listing
                    case Operacija.KreirajListing:
                        return Odgovor.Uspeh(Kontroler.Instance.KreirajListing(
                            ReadType<Listing>(zahtev.Objekat)!));

                    case Operacija.PromeniListing:
                        return Odgovor.Uspeh(Kontroler.Instance.PromeniListing(
                            ReadType<Listing>(zahtev.Objekat)!));

                    case Operacija.PretraziListing:
                        return Odgovor.Uspeh(Kontroler.Instance.PretraziListing(
                            ReadType<Listing>(zahtev.Objekat)!));

                    case Operacija.VratiListuListing:
                        return Odgovor.Uspeh(Kontroler.Instance.VratiListuListing(
                            ReadType<Listing>(zahtev.Objekat)!));
                    #endregion

                    default:
                        return Odgovor.Neuspeh($"Operacija {zahtev.Operacija} još uvek nije implementirana.");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                return Odgovor.Neuspeh(ex.Message);
            }
        }

        public void Stop()
        {
            serializer.Close();

            try
            {
                clientSocket.Shutdown(SocketShutdown.Both);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            clientSocket.Close();
        }
    }
}
