using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Common.Komunikacija
{
    public class JsonNetworkSerializer
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            Converters = { new JsonStringEnumConverter() },
            ReferenceHandler = ReferenceHandler.Preserve,
        };

        private readonly NetworkStream stream;
        private readonly StreamReader reader;
        private readonly StreamWriter writer;

        public JsonNetworkSerializer(Socket s)
        {
            stream = new NetworkStream(s);
            reader = new StreamReader(stream);
            writer = new StreamWriter(stream)
            {
                AutoFlush = true
            };
        }

        public void Send(object poruka)
        {
            SendLine(Serialize(poruka));
        }

        public string Serialize(object poruka)
        {
            return JsonSerializer.Serialize(poruka, poruka.GetType(), Options);
        }

        public void SendLine(string json)
        {
            writer.WriteLine(json);
        }

        public T Receive<T>()
        {
            return Deserialize<T>(ReceiveLine());
        }

        public string ReceiveLine()
        {
            string? json = reader.ReadLine();

            if (json == null)
            {
                throw new IOException("Veza je prekinuta.");
            }

            return json;
        }

        public T Deserialize<T>(string json)
        {
            T? poruka = JsonSerializer.Deserialize<T>(json, Options);

            if (poruka == null)
            {
                throw new IOException("Primljena je prazna poruka.");
            }

            return poruka;
        }

        public T? ReadType<T>(object? podaci) where T : class
        {
            return podaci == null ? null : JsonSerializer.Deserialize<T>((JsonElement)podaci, Options);
        }

        public void Close()
        {
            try
            {
                writer.Dispose();
                reader.Dispose();
                stream.Dispose();
            }
            catch (Exception)
            {
            }
        }
    }
}
