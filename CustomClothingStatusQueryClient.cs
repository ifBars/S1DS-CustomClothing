using System.IO;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json;

namespace S1DSMod.CustomClothing;

internal sealed class CustomClothingStatusQueryClient
{
    public Task<CustomClothingManifest> FetchCustomClothingManifestAsync(string host, int port)
    {
        return Task.Run(() =>
        {
            try
            {
                string json = SendCommand(host, port, AddonMetadata.ManifestCommand, receiveTimeoutMs: 10000);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new CustomClothingManifest();
                }

                CustomClothingManifestResponse? response = JsonConvert.DeserializeObject<CustomClothingManifestResponse>(json);
                if (response == null)
                {
                    return new CustomClothingManifest();
                }

                if (!response.Success)
                {
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(response.Error)
                        ? "Server rejected the custom clothing manifest request."
                        : response.Error);
                }

                return response.Manifest ?? new CustomClothingManifest();
            }
            catch (IOException)
            {
                return new CustomClothingManifest();
            }
        });
    }

    public Task<CustomClothingAssetPayload> FetchCustomClothingAssetAsync(string host, int port, string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            throw new ArgumentException("Item id cannot be empty.", nameof(itemId));
        }

        return Task.Run(() =>
        {
            string json = SendCommand(host, port, $"{AddonMetadata.AssetCommand} {itemId}", receiveTimeoutMs: 15000);
            CustomClothingAssetResponse? response = JsonConvert.DeserializeObject<CustomClothingAssetResponse>(json ?? string.Empty);
            if (response == null)
            {
                throw new InvalidOperationException($"Server returned an empty custom clothing asset response for '{itemId}'.");
            }

            if (!response.Success)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(response.Error)
                    ? $"Server rejected the custom clothing asset request for '{itemId}'."
                    : response.Error);
            }

            return response.Asset ?? throw new InvalidOperationException($"Server returned no custom clothing asset payload for '{itemId}'.");
        });
    }

    private static string SendCommand(string host, int port, string command, int receiveTimeoutMs)
    {
        using TcpClient client = new TcpClient();
        client.SendTimeout = receiveTimeoutMs;
        client.ReceiveTimeout = receiveTimeoutMs;
        client.Connect(host, port);

        using NetworkStream stream = client.GetStream();
        using StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, true) { AutoFlush = true };
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8, false, 1024, true);
        writer.WriteLine(command);
        string? response = reader.ReadLine();
        if (response == null)
        {
            throw new IOException($"Server closed the connection while handling '{command}'.");
        }

        return response;
    }
}
