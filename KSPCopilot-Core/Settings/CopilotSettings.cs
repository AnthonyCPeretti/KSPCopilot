using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace KSPCopilot.Core.Settings
{
    /// <summary>
    /// Gerenciador de configuracoes persistidas em GameData/KSPCopilot/PluginData/settings.cfg.
    /// Ficar dentro de PluginData garante que o ModuleManager ignore o arquivo e preserve o cache de loading.
    /// </summary>
    public sealed class CopilotSettings
    {
        private const string RootNodeName = "KSP_COPILOT_SETTINGS";
        private static CopilotSettings _instance;

        private readonly Dictionary<string, Vector2> _windowPositions = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _boolValues = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _doubleValues = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _stringValues = new Dictionary<string, string>(StringComparer.Ordinal);

        public static CopilotSettings Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new CopilotSettings();
                    _instance.Load();
                }
                return _instance;
            }
        }

        public string SettingsFilePath
        {
            get
            {
                return Path.Combine(
                    KSPUtil.ApplicationRootPath,
                    "GameData",
                    "KSPCopilot",
                    "PluginData",
                    "settings.cfg");
            }
        }

        public Vector2 GetWindowPosition(string windowId, Vector2 defaultPos)
        {
            Vector2 pos;
            if (_windowPositions.TryGetValue(windowId, out pos))
            {
                return pos;
            }
            return defaultPos;
        }

        public void SetWindowPosition(string windowId, Vector2 pos, bool saveImmediately = true)
        {
            _windowPositions[windowId] = pos;
            if (saveImmediately) Save();
        }

        public bool GetBool(string key, bool defaultValue)
        {
            bool v;
            return _boolValues.TryGetValue(key, out v) ? v : defaultValue;
        }

        public void SetBool(string key, bool value, bool saveImmediately = true)
        {
            _boolValues[key] = value;
            if (saveImmediately) Save();
        }

        public double GetDouble(string key, double defaultValue)
        {
            double v;
            return _doubleValues.TryGetValue(key, out v) ? v : defaultValue;
        }

        public void SetDouble(string key, double value, bool saveImmediately = true)
        {
            _doubleValues[key] = value;
            if (saveImmediately) Save();
        }

        public string GetString(string key, string defaultValue)
        {
            string v;
            return _stringValues.TryGetValue(key, out v) ? v : defaultValue;
        }

        public void SetString(string key, string value, bool saveImmediately = true)
        {
            _stringValues[key] = value ?? string.Empty;
            if (saveImmediately) Save();
        }

        public void Load()
        {
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path)) return;

                ConfigNode fileNode = ConfigNode.Load(path);
                if (fileNode == null) return;

                ConfigNode root = fileNode.GetNode(RootNodeName) ?? fileNode;

                ConfigNode windows = root.GetNode("WINDOWS");
                if (windows != null)
                {
                    ConfigNode[] entries = windows.GetNodes("WINDOW");
                    for (int i = 0; i < entries.Length; i++)
                    {
                        string id = entries[i].GetValue("id");
                        float x, y;
                        if (!string.IsNullOrEmpty(id) &&
                            float.TryParse(entries[i].GetValue("x"), NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                            float.TryParse(entries[i].GetValue("y"), NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                        {
                            _windowPositions[id] = new Vector2(x, y);
                        }
                    }
                }

                ConfigNode bools = root.GetNode("BOOLS");
                if (bools != null)
                {
                    for (int i = 0; i < bools.values.Count; i++)
                    {
                        ConfigNode.Value val = bools.values[i];
                        bool parsed;
                        if (bool.TryParse(val.value, out parsed))
                        {
                            _boolValues[val.name] = parsed;
                        }
                    }
                }

                ConfigNode doubles = root.GetNode("DOUBLES");
                if (doubles != null)
                {
                    for (int i = 0; i < doubles.values.Count; i++)
                    {
                        ConfigNode.Value val = doubles.values[i];
                        double parsed;
                        if (double.TryParse(val.value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                        {
                            _doubleValues[val.name] = parsed;
                        }
                    }
                }

                ConfigNode strings = root.GetNode("STRINGS");
                if (strings != null)
                {
                    for (int i = 0; i < strings.values.Count; i++)
                    {
                        ConfigNode.Value val = strings.values[i];
                        _stringValues[val.name] = val.value ?? string.Empty;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KSPCopilot.Core] Falha ao carregar settings.cfg: " + ex.Message);
            }
        }

        public void Save()
        {
            try
            {
                string path = SettingsFilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var root = new ConfigNode(RootNodeName);

                var windows = root.AddNode("WINDOWS");
                foreach (KeyValuePair<string, Vector2> kv in _windowPositions)
                {
                    var entry = windows.AddNode("WINDOW");
                    entry.AddValue("id", kv.Key);
                    entry.AddValue("x", kv.Value.x.ToString("F1", CultureInfo.InvariantCulture));
                    entry.AddValue("y", kv.Value.y.ToString("F1", CultureInfo.InvariantCulture));
                }

                var bools = root.AddNode("BOOLS");
                foreach (KeyValuePair<string, bool> kv in _boolValues)
                {
                    bools.AddValue(kv.Key, kv.Value.ToString());
                }

                var doubles = root.AddNode("DOUBLES");
                foreach (KeyValuePair<string, double> kv in _doubleValues)
                {
                    doubles.AddValue(kv.Key, kv.Value.ToString("G", CultureInfo.InvariantCulture));
                }

                var strings = root.AddNode("STRINGS");
                foreach (KeyValuePair<string, string> kv in _stringValues)
                {
                    strings.AddValue(kv.Key, kv.Value ?? string.Empty);
                }

                var wrapper = new ConfigNode();
                wrapper.AddNode(root);
                wrapper.Save(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KSPCopilot.Core] Falha ao salvar settings.cfg: " + ex.Message);
            }
        }
    }
}

