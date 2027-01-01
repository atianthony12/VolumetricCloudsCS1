using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ColossalFramework;
using UnityEngine;
using VolumetricClouds.Sky;

namespace VolumetricClouds.Bench
{
    /// <summary>What a table is worth nothing without: the machine, the city, the view, the state at the start. Read before a run touches anything.</summary>
    internal sealed class BenchHeader
    {
        /// <summary>Name and value, in the order they are printed.</summary>
        public readonly List<KeyValuePair<string, string>> Lines = new List<KeyValuePair<string, string>>();

        public DateTime Started;

        private void Add(string name, string value)
        {
            Lines.Add(new KeyValuePair<string, string>(name, value));
        }

        public static BenchHeader Read(string planName, List<BenchCase> plan, Camera camera, bool paused, int speed)
        {
            var h = new BenchHeader { Started = DateTime.Now };
            h.Add("build", "BENCH BUILD (performance branch), never to be released");
            h.Add("mod version", Mod.Version + " (assembly " + Assembly.GetExecutingAssembly().GetName().Version + ")");
            h.Add("plan", planName + ", " + plan.Count + " cases, about " + F(BenchPlan.EstimateSeconds(plan), "F0") + " s planned");
            h.Add("started", h.Started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

            SimulationManager simulation = Singleton<SimulationManager>.instance;
            h.Add("city", simulation.m_metaData != null ? simulation.m_metaData.m_CityName : "?");
            h.Add("simulation", (paused ? "paused" : "running") + ", speed " + speed);

            h.Add("screen", Screen.width + "x" + Screen.height + (Screen.fullScreen ? " fullscreen" : " windowed"));
            h.Add("frame limits", "vSyncCount " + QualitySettings.vSyncCount + ", targetFrameRate " + Application.targetFrameRate +
                                  ", refresh rate " + Screen.currentResolution.refreshRate + " Hz");
            h.Add("GPU", SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsMemorySize + " MB");
            h.Add("graphics API", SystemInfo.graphicsDeviceType + " (" + SystemInfo.graphicsDeviceVersion + ")");
            h.Add("CPU", SystemInfo.processorType + ", " + SystemInfo.processorCount + " logical cores");
            h.Add("RAM", SystemInfo.systemMemorySize + " MB");

            h.Add("sun", "elevation " + F(BenchRun.SunElevation, "F1") + " deg, hour " + F(BenchRun.Hour, "F2"));
            if (Singleton<WeatherManager>.exists)
            {
                WeatherManager weather = Singleton<WeatherManager>.instance;
                h.Add("the game's own weather", "rain " + F(weather.m_currentRain, "F2") + ", cloud " + F(weather.m_currentCloud, "F2") +
                                                ", fog " + F(weather.m_currentFog, "F2") + ", ground wetness " + F(weather.m_groundWetness, "F2"));
            }

            Transform t = camera.transform;
            Vector3 p = t.position, r = t.eulerAngles;
            h.Add("camera", "position " + F(p.x, "F1") + " " + F(p.y, "F1") + " " + F(p.z, "F1") + ", rotation " + F(r.x, "F2") + " " + F(r.y, "F2") + " " +
                            F(r.z, "F2") + ", field of view " + F(camera.fieldOfView, "F1"));

            h.Add("baselines", "the plain mod defaults of each preset (alternate defaults in force in this city: " +
                               (Profiles.LightAndShadeNow ? "yes" : "no") + "; never used for a baseline)");
            h.Add("cloud shaders", (CloudShaders.Lite ? "simpler" : "whole") + ", extras " + (CloudShaders.PlusOn ? "on" : "off") + " at the start" +
                                   (CloudShaders.ShadowMap == null ? ", no cloud shadows" : ""));
            h.Add("player's rows left as they are", "simpler clouds " + YesNo(Settings.SimplerClouds.value) +
                                                    ", larger weather pattern " + YesNo(Settings.LargerWeatherPattern.value) +
                                                    ", quality preset " + UI.SettingsCatalog.PresetName(Settings.QualityPreset.value));
            return h;
        }

        private static string YesNo(bool value)
        {
            return value ? "on" : "off";
        }

        private static string F(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
