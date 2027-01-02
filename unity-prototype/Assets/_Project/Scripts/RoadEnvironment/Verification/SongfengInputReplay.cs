using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;

namespace Xingzhe.RoadEnvironment
{
    public sealed class SongfengInputReplay : MonoBehaviour
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const float Step = 1f / 24f;
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static readonly FieldInfo JourneyField = typeof(JingyanggangDriver).GetField("journey", Private);
        string input, output;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartWhenRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-songfengReplay");
            if (at < 0 || at + 2 >= args.Length) return;
            var runner = new GameObject("Songfeng recorded inputs").AddComponent<SongfengInputReplay>();
            runner.input = args[at + 1];
            runner.output = args[at + 2];
        }

        public static YangguJourney EnterFromWarrant(JingyanggangDriver driver)
        {
            driver.Route.Leave();
            var journey = YangguJourney.Load("1|3643");
            JourneyField.SetValue(driver, journey);
            typeof(JingyanggangDriver).GetMethod("EnterStreet", Private).Invoke(driver, null);
            driver.Hero.position = new Vector3(100, 0, 12);
            var street = typeof(JingyanggangDriver).GetMethod("StreetFrame", Private);
            street.Invoke(driver, new object[] { Vector3.zero, true });
            Require(journey.StreetStep == Street.Warrant, "Could not earn the warrant.");
            street.Invoke(driver, new object[] { Vector3.zero, true });
            Require(journey.Departed && driver.Route.gameObject.activeInHierarchy, "Could not enter the road.");
            return journey;
        }

        public static Transform StageJarTrial(JingyanggangDriver driver, int post)
        {
            var route = driver.Route;
            var game = route.EnvironmentGame;
            if (game.Journey.Posts == 0 && post == 1) Require(game.Journey.Secure(0), "Missing yard checkpoint.");
            Require(game.Journey.Posts == post, "Incorrect jar checkpoint.");
            game.Retry();
            int side = post == 0 ? 1 : -1;
            float center = post == 0 ? Highway.First : Highway.Second;
            var jar = route.KnockbackJars.Where(j => Mathf.Sign(j.localPosition.x) == side &&
                    Mathf.Abs(j.localPosition.z - center) < 8)
                .OrderBy(j => side * j.localPosition.z).First();
            float foeZ = jar.localPosition.z - side * .05f;
            game.X = side * 4.65f;
            game.Z = foeZ - side * 1.45f;
            game.Hp = game.Journey.MaxHp - 30;
            game.Active = true;
            game.Foes.Clear();
            game.Foes.Add(new Highway.Foe(0, side * 4.8f, foeZ) { Stun = 240 });
            route.ResetActors(restoreJars: true);
            game.Counter = 44;
            return jar;
        }

        public static void Drive(JingyanggangDriver driver, Vector3 move, bool use, bool more, bool retry,
            bool attack, bool guard)
        {
            driver.ApplyRecordedHighwayInput(move, use, more, retry, attack, guard, false, Step);
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureFramerate = 24;
            yield return null;
            yield return null;

            StreamWriter log = null;
            string[][] rows;
            JingyanggangDriver driver;
            RoadEnvironmentController weather;
            try
            {
                rows = File.ReadLines(input).Where(line => !string.IsNullOrWhiteSpace(line))
                    .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
                Require(rows.Length > 0, "No recorded inputs.");
                driver = FindAnyObjectByType<JingyanggangDriver>();
                weather = driver.Route.GetComponent<RoadEnvironmentController>();
                Require(weather && driver.TownPreview && driver.Route.EnvironmentGame != null, "Expected the integrated road preview.");
                driver.enabled = false;
                Directory.CreateDirectory(output);
                log = File.CreateText(Path.Combine(output, "replay.txt"));
                log.WriteLine($"Unity {Application.unityVersion}; {SystemInfo.graphicsDeviceType}; {Screen.width}x{Screen.height}");
            }
            catch (Exception exception)
            {
                log?.Dispose();
                Debug.LogException(exception);
                Application.Quit(1);
                yield break;
            }

            int next = 0;
            var knownWaves = new HashSet<string>();
            Transform trialJar = null;
            for (int tick = 0; next < rows.Length; tick++)
            {
                bool passed;
                try
                {
                    while (next < rows.Length && Integer(rows[next][0]) == tick)
                    {
                        var row = rows[next++];
                        switch (row[1])
                        {
                            case "warrant":
                                Require(EnterFromWarrant(driver).ClaimStaff(), "Warrant replay could not claim the staff.");
                                break;
                            case "weather":
                                weather.SelectWeather((RoadWeatherPreset)Integer(row[2]), Flag(row[3]));
                                break;
                            case "drive":
                                Drive(driver, new Vector3(Number(row[2]), 0, Number(row[3])),
                                    Flag(row[4]), Flag(row[5]), Flag(row[6]), Flag(row[7]), Flag(row[8]));
                                break;
                            case "bag":
                                driver.Route.Inventory(Flag(row[2]), 2, Flag(row[3]), Flag(row[4]));
                                break;
                            case "lock":
                                driver.Route.EnvironmentGame.ToggleLock();
                                break;
                            case "defeat":
                                Require(driver.Route.EnvironmentGame.Hp == 0, "Did not reproduce the recorded defeat.");
                                log.WriteLine($"frame {tick}: natural defeat at post {row[2]}");
                                break;
                            case "retry":
                                var reentry = driver.Route.EnvironmentGame;
                                Require(reentry.Journey.Posts == Integer(row[2]) && Math.Abs(reentry.Z - Number(row[3])) < .001 &&
                                    reentry.Hp == reentry.Journey.MaxHp && reentry.Energy == 100 &&
                                    weather.Weather == (RoadWeatherPreset)Integer(row[4]), "Checkpoint differs from the Unity Play recording.");
                                log.WriteLine($"frame {tick}: retry at post {row[2]}, z={row[3]}, HP={reentry.Hp}, energy={reentry.Energy}");
                                break;
                            case "jar":
                                trialJar = StageJarTrial(driver, Integer(row[2]));
                                break;
                            case "jarHit":
                                var jars = driver.Route.KnockbackJars.Where(j => !j.gameObject.activeSelf).ToArray();
                                Require(jars.Length == 1 && jars[0] == trialJar &&
                                    driver.Route.EnvironmentGame.Hp == Integer(row[2]), "Jar collision differs from the Unity Play recording.");
                                log.WriteLine($"frame {tick}: nearest jar only, {trialJar.localPosition}, HP stayed {row[2]}");
                                break;
                            case "finish":
                                var final = driver.Route.EnvironmentGame;
                                Require(final.Journey.Finished && final.Journey.Save() == row[2] &&
                                    final.Hp == Integer(row[3]) && knownWaves.Count == 5, "Final road state differs from the Unity Play recording.");
                                log.WriteLine($"frame {tick}: five waves and exit verified, {row[2]}, HP={row[3]}");
                                break;
                            default:
                                throw new InvalidOperationException("Unknown recorded input " + row[1]);
                        }
                    }

                    var game = driver.Route.EnvironmentGame;
                    if (!trialJar && game.Active && game.Hp > 0 && knownWaves.Add($"{game.Journey.Posts}:{game.Wave}"))
                        log.WriteLine($"frame {tick}: entered wave {game.Journey.Posts}:{game.Wave}");
                    Require(tick <= 8000, "Replay did not consume all input rows.");
                    passed = true;
                }
                catch (Exception exception)
                {
                    log.WriteLine($"Failure at frame {tick}: {exception}");
                    Debug.LogException(exception);
                    log.Dispose();
                    Application.Quit(1);
                    passed = false;
                }
                if (!passed) yield break;
                yield return null;
            }
            log.WriteLine("PASS");
            log.Dispose();
            Application.Quit(0);
        }

        static bool Flag(string value) => value == "1";
        static int Integer(string value) => int.Parse(value, Invariant);
        static float Number(string value) => float.Parse(value, Invariant);
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
