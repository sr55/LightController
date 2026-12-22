// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Program.cs" company="LightController Project (http://github.com/sr55/LightController)">
//   This file is part of the LightController source code - It may be used under the terms of the MIT License.
// </copyright>
// <summary>
// --------------------------------------------------------------------------------------------------------------------

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LightController.API;
using LightController.API.Model;
using LightController.Helpers;
using LightController.Win.Demo.LightModes;
using LightController.Win.Demo.Services.Config;
using LightController.Win.Demo.Services.Config.Model;

namespace LightController.Win.Demo
{
    public class Program
    {
        // Config
        private static ConfigService configService = new ConfigService();

        public static async Task Main(string[] args)
        {
            configService.Init();
            ConfigOptions options = configService.GetConfig();

            Console.WriteLine("# SMART Led Lights Controller");
            Console.WriteLine("  - Base URL: " + options.LightsUrl);
            Console.WriteLine();

            string musicFile = null;
            if (options.Mode == 1)
            {
                musicFile = SelectMusicFile();
                if (musicFile == null)
                {
                    return;
                }
            }

            // Login
            Authentication auth = new Authentication(options.LightsUrl);
            LoginResponse authResponse = auth.Login();

            if (!auth.Verify(authResponse))
            {
                Console.WriteLine(Environment.NewLine + "Press Any Key to exit!");
                Console.Read();
            }

            // Setup Mode
            Mode modeService = new Mode(options.LightsUrl);
            modeService.GetMode(authResponse);
            using RealTime realTimeMode = new RealTime(options.LightsUrl, 7777, options.LedCount, options.IsRGBWSet, options.UdpProtocolVersion);

            // Setup Brightness
            Brightness brightness = new Brightness(options.LightsUrl);
            brightness.GetBrightness(authResponse);
            brightness.SetBrightness(authResponse, 100);

            // Status
            Status status = new Status(options.LightsUrl);
            status.GetStatus(authResponse);
            status.GetDeviceName(authResponse);


            switch (options.Mode)
            {
                case 1: // A Demo Mode
                    CarolDemoMode carolDemoMode = new CarolDemoMode(options.LedCount, options.IsRGBWSet, realTimeMode);
                    ConsoleOutput.WriteLine("Press enter to begin.", ConsoleColor.White);
                    Console.Read();
                    Task t = carolDemoMode.Run(authResponse, options, modeService, musicFile);
                    t.Wait();
                    break;

                case 2: // Flash each LED to allow mapping
                    MapLinesMode mapTreeLightsMode = new MapLinesMode(options.LedCount, realTimeMode);
                    Console.Read();
                    if (modeService.SetMode(authResponse, "rt")?.Code != 1000)
                    {
                        throw new InvalidOperationException("Unable to enter realtime mode for mapping.");
                    }

                    Task t2 = mapTreeLightsMode.Run(authResponse, options.DebugMode, options.UdpFrameIntervalMs);
                    t2.Wait();
                    break;

                case 4: // Reset

                    break;
            }

            // Reset when done.
            modeService.SetMode(authResponse, "movie");
            brightness.SetBrightness(authResponse, 80);

            Console.WriteLine(Environment.NewLine + "Press Any Key to exit!");

            Console.Read();
        }

        private static string SelectMusicFile()
        {
            string[] files = Directory.GetFiles(Directory.GetCurrentDirectory())
                .Where(path => string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();

            if (files.Length == 0)
            {
                Console.WriteLine("No WAV files found in the working directory: " + Directory.GetCurrentDirectory());
                return null;
            }

            Console.WriteLine("Choose a WAV file:");
            for (int i = 0; i < files.Length; i++)
            {
                Console.WriteLine($"  {i + 1}. {Path.GetFileName(files[i])}");
            }

            while (true)
            {
                Console.Write("Enter a number: ");
                string input = Console.ReadLine();
                if (input == null)
                {
                    Console.WriteLine("No selection was made; exiting.");
                    return null;
                }

                if (int.TryParse(input, out int selection) && selection >= 1 && selection <= files.Length)
                {
                    return files[selection - 1];
                }

                Console.WriteLine($"Enter a number between 1 and {files.Length}.");
            }
        }
    }
}
