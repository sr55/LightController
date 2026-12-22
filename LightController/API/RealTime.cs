// --------------------------------------------------------------------------------------------------------------------
// <copyright file="RealTime.cs" company="LightController Project (http://github.com/sr55/LightController)">
//   This file is part of the LightController source code - It may be used under the terms of the MIT License.
// </copyright>
// <summary>
//   Defines the RealTime type.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;

namespace LightController.API
{
    using System;
    using System.Collections.Generic;
    using LightController.API.FrameData;
    using LightController.API.Model;
    using LightController.Helpers;

    public class RealTime : IDisposable
    {
        private readonly string baseUrl;
        private readonly int port;
        private readonly int ledCount;
        private readonly bool isRgbw;
        private readonly string ipAddress;
        private readonly int udpProtocolVersion;
        private UdpClient udpClient;
        private bool disposed;

        private string httpRealtimeFrameUrl = "/xled/v1/led/rt/frame";

        public RealTime(string baseUrl, int port, int ledCount, bool isRgbw)
            : this(baseUrl, port, ledCount, isRgbw, 1)
        {
        }

        public RealTime(string baseUrl, int port, int ledCount, bool isRgbw, int udpProtocolVersion)
        {
            if (udpProtocolVersion != 1 && udpProtocolVersion != 3)
            {
                throw new ArgumentOutOfRangeException(nameof(udpProtocolVersion), "UDP protocol version must be 1 or 3.");
            }

            this.baseUrl = baseUrl;
            this.port = port;
            this.ledCount = ledCount;
            this.isRgbw = isRgbw;
            this.udpProtocolVersion = udpProtocolVersion;
            this.ipAddress = baseUrl.Replace("http://", string.Empty, StringComparison.InvariantCultureIgnoreCase);
        }

        public void SendFrame(LoginResponse auth, List<Led> ledSet, bool isDebugMode, int frameNumber)
        {
            this.SendFrame(auth, ledSet, isDebugMode, frameNumber, null);
        }

        public void SendFrame(LoginResponse auth, List<Led> ledSet, bool isDebugMode, int frameNumber, double? playbackSeconds)
        {
            ObjectDisposedException.ThrowIf(this.disposed, this);
            string message = playbackSeconds.HasValue
                ? FormattableString.Invariant($"  - {playbackSeconds.Value:F2}s: Sending Frame {frameNumber} (UDP)")
                : $"  - Sending Frame {frameNumber} (UDP)";
            ConsoleOutput.WriteLine(message, ConsoleColor.Yellow);

            byte[] frame = GenerateFrame(ledSet);
            byte[] token = Convert.FromBase64String(auth.Authentication_token);
            if (token.Length != 8)
            {
                throw new ArgumentException("The UDP authentication token must decode to 8 bytes.", nameof(auth));
            }

            int fragmentSize = this.udpProtocolVersion == 3 ? 900 : frame.Length;
            if (this.udpProtocolVersion == 1 && (this.ledCount < 1 || this.ledCount > 255))
            {
                throw new InvalidOperationException("UDP protocol version 1 supports 1 to 255 LEDs.");
            }

            if (frame.Length == 0 || (this.udpProtocolVersion == 3 && frame.Length > 256 * fragmentSize))
            {
                throw new InvalidOperationException("Frame size is outside the UDP protocol limits.");
            }

            this.udpClient ??= new UdpClient(this.ipAddress, this.port);
            int headerSize = this.udpProtocolVersion == 3 ? 12 : 10;
            for (int offset = 0, fragment = 0; offset < frame.Length; offset += fragmentSize, fragment++)
            {
                int length = Math.Min(fragmentSize, frame.Length - offset);
                byte[] packet = new byte[headerSize + length];
                packet[0] = (byte)this.udpProtocolVersion;
                Buffer.BlockCopy(token, 0, packet, 1, token.Length);
                if (this.udpProtocolVersion == 1)
                {
                    packet[9] = (byte)this.ledCount;
                }
                else
                {
                    packet[11] = (byte)fragment;
                }

                Buffer.BlockCopy(frame, offset, packet, headerSize, length);
                UDPHelper.SendFrame(this.udpClient, packet, isDebugMode);
            }
        }

        public void Dispose()
        {
            if (!this.disposed)
            {
                this.udpClient?.Dispose();
                this.disposed = true;
            }
        }

        public void SendFrameHttp(LoginResponse token, List<Led> ledSet, bool isDebugMode, int frameNumber)
        {
            ObjectDisposedException.ThrowIf(this.disposed, this);
            ConsoleOutput.WriteLine(string.Format("  - Sending Frame {0} (HTTP)", frameNumber), ConsoleColor.Yellow);

            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers.Add("X-Auth-Token", token.Authentication_token);

            byte[] frame = GenerateFrame(ledSet);

            var task = Task.Run(async () => await HttpHelper.MakePOSTRequest(this.baseUrl + this.httpRealtimeFrameUrl, frame, headers, "application/octet-stream"));
            task.Wait();

            if (task.Result != null && task.Result.WasSuccessful)
            {
                VerifyResponse response = JsonSerializer.Deserialize<VerifyResponse>(task.Result.JsonResponse, HttpHelper.JsonOptions);
                if (response != null)
                {
                    ConsoleOutput.WriteLine(string.Format("    Frame Reply: {0}", response.Code), ConsoleColor.Cyan);
                }
            }
            else
            {
                ConsoleOutput.WriteLine(string.Format("    Failed to send frame ({0})", task.Result?.JsonResponse), ConsoleColor.Red);
            }
        }

        public List<Led> GenerateSampleLedSet()
        {
            Random rnd = new Random();

            List<Led> leds = new List<Led>();

            for (int i = 0; i < this.ledCount; i++)
            {
                int randomNumber = rnd.Next(1, 4);

                Led led;
                switch (randomNumber)
                {
                    case 1:
                        led = new Led(255, 0, 0, 0);
                        break;
                    case 2:
                        led = new Led(0, 255, 0, 0);
                        break;
                    case 3:
                        led = new Led(0, 0, 255, 0);
                        break;
                    default:
                        led = new Led(0, 0, 0, 255);
                        break;
                }

                leds.Add(led);
            }
           
            return leds;
        }
        
        private byte[] GenerateFrame(List<Led> ledSet)
        {
            int bytesPerLed = this.isRgbw ? 4 : 3;
            byte[] frame = new byte[this.ledCount * bytesPerLed];
            int bytePosition = 0;

            foreach (Led led in ledSet)
            {
                byte[] ledColour = this.GenerateLedColourPacket(led.White, led.Red, led.Green, led.Blue);

                Buffer.BlockCopy(ledColour, 0, frame, bytePosition, ledColour.Length);
                bytePosition += bytesPerLed;
            }

            return frame;
        }

        private byte[] GenerateLedColourPacket(int w, int r, int g, int b)
        {
            if (this.isRgbw)
            {
                byte[] led = new byte[4];
                led[0] = Convert.ToByte(w);
                led[1] = Convert.ToByte(r);
                led[2] = Convert.ToByte(g);
                led[3] = Convert.ToByte(b);
                return led;
            }
            else
            {
                byte[] led = new byte[3];
                led[0] = Convert.ToByte(r);
                led[1] = Convert.ToByte(g);
                led[2] = Convert.ToByte(b);
                return led;
            }
        }
    }
}
