using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SilentBearing
{
    internal class PerformancePresetInfo
    {
        public string Id;
        public string Title;
        public string Subtitle;
        public string ShortLabel;
        public string Hardware;
        public string ExpectedFps;
        public string Description;
        public int RecommendedRamGb;
    }

    internal static class PerformancePresets
    {
        public static readonly PerformancePresetInfo[] All = new[]
        {
            new PerformancePresetInfo
            {
                Id = "potato",
                Title = "Ультра-FPS",
                Subtitle = "60–110 FPS • Встройка / GT",
                ShortLabel = "Ультра-FPS",
                Hardware = "Intel UHD / Vega 3–8 / GT 1030 / GTX 750 Ti (4–6 ГБ ОЗУ)",
                ExpectedFps = "~60–110 FPS",
                Description = "Отключает шейдеры Iris и Voxy LOD, убирает тяжёлую траву и листву, дальность 5 чанков, минимум частиц, лёгкий звук (8 лучей) и без динамического света TaCZ.",
                RecommendedRamGb = 4
            },
            new PerformancePresetInfo
            {
                Id = "low",
                Title = "Слабый ПК",
                Subtitle = "60–100 FPS • GTX 1050",
                ShortLabel = "Слабый ПК",
                Hardware = "GTX 950 / 1050 Ti / RX 560 / мощная встройка (6–8 ГБ ОЗУ)",
                ExpectedFps = "~60–100 FPS",
                Description = "Без шейдеров и Voxy, дальность 8 чанков, плавное освещение, без тяжёлых ресурспаков листвы, упрощённая акустика (12 лучей), сохранены прицелы и вспышки TaCZ.",
                RecommendedRamGb = 6
            },
            new PerformancePresetInfo
            {
                Id = "balanced",
                Title = "Средний ПК",
                Subtitle = "55–90 FPS • GTX 1660 / RTX",
                ShortLabel = "Средний ПК",
                Hardware = "GTX 1660 / RTX 2060–3060 / RX 6600 (8–16 ГБ ОЗУ)",
                ExpectedFps = "~55–90 FPS (с шейдерами)",
                Description = "Шейдеры Radiance (тени 4) и дальняя прорисовка Voxy LOD (12 секций), реалистичная трава и листва, полная звуковая физика (18 лучей) и все эффекты TaCZ.",
                RecommendedRamGb = 8
            },
            new PerformancePresetInfo
            {
                Id = "ultra",
                Title = "Максимум",
                Subtitle = "70–140+ FPS • RTX 3070+",
                ShortLabel = "Максимум",
                Hardware = "RTX 3070 / 4060 Ti / 4070+ / RX 6800+ (16+ ГБ ОЗУ)",
                ExpectedFps = "~70–140+ FPS (с шейдерами)",
                Description = "Шейдеры Radiance (тени 8), Voxy LOD на 24 секции, симуляция 8 чанков, максимум частиц, дальние рэгдоллы (96 блоков) и максимальная акустика (24 луча).",
                RecommendedRamGb = 10
            }
        };

        private static readonly string[] HeavyResourcePackKeywords = new[]
        {
            "Better-Leaves",
            "Grassrise",
            "The_Lost_Soul_Realistic_Grass",
            "TLS_Crisp_Nature_2K",
            "TLS_Global_Realism_512x",
            "TLS_Global_Realism_256x"
        };

        private static readonly string[] StandardVisualPacks = new[]
        {
            "file/The_Lost_Soul_Realistic_Grass.zip",
            "file/Better-Leaves-9.6.zip",
            "file/Grassrise-1.0.2-mc1.21.x.zip",
            "file/The_Lost_Soul_Realistic_Grass_Full",
            "file/TLS_Global_Realism_256x"
        };

        public static PerformancePresetInfo GetById(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                foreach (var p in All)
                    if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                        return p;
            }
            return All[2]; // balanced default
        }

        public static string GetShortLabel(string id)
        {
            if (string.IsNullOrEmpty(id) || string.Equals(id, "custom", StringComparison.OrdinalIgnoreCase))
                return "Свой";
            return GetById(id).ShortLabel;
        }

        public static string ApplyPreset(string gameDir, string presetId, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
                return "Папка сборки не найдена";

            string id = (presetId ?? "balanced").Trim().ToLowerInvariant();
            if (id != "potato" && id != "low" && id != "balanced" && id != "ultra")
                return "Шаблон не изменён (режим «Свой»)";

            string cfgDir = Path.Combine(gameDir, "config");
            Directory.CreateDirectory(cfgDir);

            int updated = 0;

            // 1. options.txt (preserves keybinds, sound volumes, language, server, custom skin pack)
            if (ApplyOptionsTxt(Path.Combine(gameDir, "options.txt"), gameDir, id)) updated++;

            // 2. Iris shaders (config/iris.properties)
            if (ApplyIris(Path.Combine(cfgDir, "iris.properties"), id)) updated++;

            // 3. Voxy LOD (config/voxy-config.json)
            if (ApplyVoxy(Path.Combine(cfgDir, "voxy-config.json"), id)) updated++;

            // 4. Sodium (config/sodium-options.json)
            if (ApplySodium(Path.Combine(cfgDir, "sodium-options.json"), id)) updated++;

            // 5. EntityCulling (config/entityculling.json)
            if (ApplyEntityCulling(Path.Combine(cfgDir, "entityculling.json"), id)) updated++;

            // 6. MoreCulling (config/moreculling.toml)
            if (ApplyMoreCulling(Path.Combine(cfgDir, "moreculling.toml"), id)) updated++;

            // 7. SoundPhysicsPerfected (config/SoundPhysicsPerfected.json5)
            if (ApplySoundPhysics(Path.Combine(cfgDir, "SoundPhysicsPerfected.json5"), id)) updated++;

            // 8. Flywheel / Create (config/flywheel-client.toml)
            if (ApplyFlywheel(Path.Combine(cfgDir, "flywheel-client.toml"), id)) updated++;

            // 9. Ragdollified (config/ragdollified-client.toml)
            if (ApplyRagdollified(Path.Combine(cfgDir, "ragdollified-client.toml"), id)) updated++;

            // 10. TaCZ client & dynamic lights (config/tacz-client.toml & tacz_x_guns_lights_addon-client.toml)
            if (ApplyTacz(Path.Combine(cfgDir, "tacz-client.toml"), id)) updated++;
            if (ApplyTaczLights(Path.Combine(cfgDir, "tacz_x_guns_lights_addon-client.toml"), id)) updated++;

            // 11. EnhancedVisuals (config/enhancedvisuals-client.json)
            if (ApplyEnhancedVisuals(Path.Combine(cfgDir, "enhancedvisuals-client.json"), id)) updated++;

            string info = GetById(id).Title;
            string msg = "Применён шаблон «" + info + "» (обновлено файлов: " + updated + ")";
            if (log != null) log(msg);
            return msg;
        }

        private static bool ApplyOptionsTxt(string path, string gameDir, string id)
        {
            if (!File.Exists(path)) return false;
            var updates = new Dictionary<string, string>(StringComparer.Ordinal);
            bool stripHeavyPacks = false;
            bool restoreStandardPacks = false;

            if (id == "potato")
            {
                updates["renderDistance"] = "5";
                updates["simulationDistance"] = "4";
                updates["entityDistanceScaling"] = "0.5";
                updates["entityShadows"] = "false";
                updates["ao"] = "false";
                updates["biomeBlendRadius"] = "0";
                updates["graphicsMode"] = "0";
                updates["particles"] = "2";
                updates["renderClouds"] = "\"false\"";
                updates["mipmapLevels"] = "0";
                updates["menuBackgroundBlurriness"] = "0";
                updates["prioritizeChunkUpdates"] = "0";
                stripHeavyPacks = true;
            }
            else if (id == "low")
            {
                updates["renderDistance"] = "8";
                updates["simulationDistance"] = "5";
                updates["entityDistanceScaling"] = "0.75";
                updates["entityShadows"] = "false";
                updates["ao"] = "true";
                updates["biomeBlendRadius"] = "1";
                updates["graphicsMode"] = "0";
                updates["particles"] = "1";
                updates["renderClouds"] = "\"false\"";
                updates["mipmapLevels"] = "2";
                updates["menuBackgroundBlurriness"] = "2";
                updates["prioritizeChunkUpdates"] = "0";
                stripHeavyPacks = true;
            }
            else if (id == "balanced")
            {
                updates["renderDistance"] = "4";
                updates["simulationDistance"] = "5";
                updates["entityDistanceScaling"] = "0.85";
                updates["entityShadows"] = "true";
                updates["ao"] = "true";
                updates["biomeBlendRadius"] = "3";
                updates["graphicsMode"] = "1";
                updates["particles"] = "1";
                updates["renderClouds"] = "\"false\"";
                updates["mipmapLevels"] = "4";
                updates["menuBackgroundBlurriness"] = "4";
                updates["prioritizeChunkUpdates"] = "0";
                restoreStandardPacks = true;
            }
            else // ultra
            {
                updates["renderDistance"] = "6";
                updates["simulationDistance"] = "8";
                updates["entityDistanceScaling"] = "1.0";
                updates["entityShadows"] = "true";
                updates["ao"] = "true";
                updates["biomeBlendRadius"] = "5";
                updates["graphicsMode"] = "1";
                updates["particles"] = "0";
                updates["renderClouds"] = "\"false\"";
                updates["mipmapLevels"] = "4";
                updates["menuBackgroundBlurriness"] = "5";
                updates["prioritizeChunkUpdates"] = "0";
                restoreStandardPacks = true;
            }

            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            var outLines = new List<string>(lines.Length + 4);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (string line in lines)
            {
                int colon = line.IndexOf(':');
                if (colon > 0)
                {
                    string key = line.Substring(0, colon);
                    if (key == "resourcePacks")
                    {
                        string val = line.Substring(colon + 1);
                        string newVal = UpdateResourcePacksList(val, gameDir, stripHeavyPacks, restoreStandardPacks);
                        outLines.Add("resourcePacks:" + newVal);
                        seen.Add(key);
                        continue;
                    }
                    string newV;
                    if (updates.TryGetValue(key, out newV))
                    {
                        outLines.Add(key + ":" + newV);
                        seen.Add(key);
                        continue;
                    }
                }
                outLines.Add(line);
            }

            foreach (var kv in updates)
            {
                if (!seen.Contains(kv.Key))
                    outLines.Add(kv.Key + ":" + kv.Value);
            }

            File.WriteAllLines(path, outLines.ToArray(), new UTF8Encoding(false));
            return true;
        }

        private static string UpdateResourcePacksList(string rawArray, string gameDir, bool stripHeavy, bool restoreStandard)
        {
            var packs = new List<string>();
            foreach (Match m in Regex.Matches(rawArray ?? "", "\"([^\"]+)\""))
            {
                string item = m.Groups[1].Value;
                if (stripHeavy && IsHeavyPack(item)) continue;
                if (!packs.Contains(item)) packs.Add(item);
            }

            if (restoreStandard)
            {
                string rpDir = Path.Combine(gameDir, "resourcepacks");
                foreach (string sp in StandardVisualPacks)
                {
                    if (packs.Contains(sp)) continue;
                    string rel = sp.StartsWith("file/") ? sp.Substring(5) : sp;
                    string full = Path.Combine(rpDir, rel);
                    if (File.Exists(full) || Directory.Exists(full))
                        packs.Add(sp);
                }
            }

            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < packs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(packs[i]).Append('"');
            }
            sb.Append(']');
            return sb.ToString();
        }

        private static bool IsHeavyPack(string packId)
        {
            foreach (string kw in HeavyResourcePackKeywords)
                if (packId.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static bool ApplyIris(string path, string id)
        {
            if (!File.Exists(path)) return false;
            bool enable = (id == "balanced" || id == "ultra");
            int shadowDist = (id == "ultra") ? 8 : 4;
            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplacePropLine(text, "enableShaders", enable ? "true" : "false");
            text = ReplacePropLine(text, "maxShadowRenderDistance", shadowDist.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyVoxy(string path, string id)
        {
            if (!File.Exists(path)) return false;
            bool enabled = (id == "balanced" || id == "ultra");
            string dist = (id == "ultra") ? "24.0" : (id == "balanced" ? "12.0" : "8.0");
            int threads = (id == "ultra") ? 4 : (id == "balanced" ? 2 : 1);

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceJsonField(text, "enabled", enabled ? "true" : "false");
            text = ReplaceJsonField(text, "enable_rendering", enabled ? "true" : "false");
            text = ReplaceJsonField(text, "ingest_enabled", enabled ? "true" : "false");
            text = ReplaceJsonField(text, "section_render_distance", dist);
            text = ReplaceJsonField(text, "service_threads", threads.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplySodium(string path, string id)
        {
            if (!File.Exists(path)) return false;
            bool fast = (id == "potato" || id == "low");
            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceJsonField(text, "weather_quality", fast ? "\"FAST\"" : "\"DEFAULT\"");
            text = ReplaceJsonField(text, "leaves_quality", fast ? "\"FAST\"" : "\"DEFAULT\"");
            text = ReplaceJsonField(text, "enable_vignette", fast ? "false" : "true");
            text = ReplaceJsonField(text, "cpu_render_ahead_limit", id == "potato" ? "2" : "3");
            text = ReplaceJsonField(text, "animate_only_visible_textures", "true");
            text = ReplaceJsonField(text, "use_entity_culling", "true");
            text = ReplaceJsonField(text, "use_fog_occlusion", "true");
            text = ReplaceJsonField(text, "use_block_face_culling", "true");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyEntityCulling(string path, string id)
        {
            if (!File.Exists(path)) return false;
            int dist = (id == "potato") ? 48 : (id == "ultra" ? 96 : 64);
            int sleep = (id == "potato") ? 15 : 10;
            bool solidLeaves = (id == "potato" || id == "low");

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceJsonField(text, "tracingDistance", dist.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJsonField(text, "sleepDelay", sleep.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJsonField(text, "tickCulling", "true");
            text = ReplaceJsonField(text, "solidLeaves", solidLeaves ? "true" : "false");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyMoreCulling(string path, string id)
        {
            if (!File.Exists(path)) return false;
            string mode = (id == "potato") ? "\"FAST\"" : "\"DEPTH\"";
            int lodRange = (id == "potato") ? 8 : (id == "low" ? 12 : 16);

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceTomlKey(text, "leavesCullingMode", mode);
            text = ReplaceTomlKey(text, "itemFrameLODRange", lodRange.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplySoundPhysics(string path, string id)
        {
            if (!File.Exists(path)) return false;
            int rays = 18, bounces = 2, maxLen = 4, range = 56, tickRate = 10, maxSounds = 36;
            bool reverb = true, expReverb = true;

            if (id == "potato")
            {
                rays = 8; bounces = 1; maxLen = 2; range = 32; tickRate = 20; maxSounds = 16;
                reverb = false; expReverb = false;
            }
            else if (id == "low")
            {
                rays = 12; bounces = 1; maxLen = 3; range = 48; tickRate = 15; maxSounds = 24;
                reverb = true; expReverb = false;
            }
            else if (id == "ultra")
            {
                rays = 24; bounces = 2; maxLen = 4; range = 64; tickRate = 10; maxSounds = 48;
                reverb = true; expReverb = true;
            }

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceJson5Field(text, "raysCast", rays.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "raysBounced", bounces.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "maxRayLength", maxLen.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "procRange", range.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "tickRate", tickRate.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "maxSounds", maxSounds.ToString(CultureInfo.InvariantCulture));
            text = ReplaceJson5Field(text, "reverb", reverb ? "true" : "false");
            text = ReplaceJson5Field(text, "experimentalReverb", expReverb ? "true" : "false");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyFlywheel(string path, string id)
        {
            if (!File.Exists(path)) return false;
            string smooth = (id == "potato") ? "\"FLAT\"" : (id == "low" ? "\"TRI_LINEAR\"" : "\"SMOOTH\"");
            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceTomlKey(text, "lightSmoothness", smooth);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyRagdollified(string path, string id)
        {
            if (!File.Exists(path)) return false;
            string rd = (id == "potato") ? "24.0" : (id == "low" ? "40.0" : (id == "balanced" ? "64.0" : "96.0"));
            string ga = (id == "potato") ? "16.0" : (id == "low" ? "24.0" : (id == "balanced" ? "48.0" : "64.0"));
            string ar = (id == "potato") ? "24.0" : (id == "low" ? "40.0" : (id == "balanced" ? "64.0" : "96.0"));

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceTomlKey(text, "renderDistance", rd);
            text = ReplaceTomlKey(text, "geckolibArmorRenderDistance", ga);
            text = ReplaceTomlKey(text, "armorRenderDistance", ar);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyTacz(string path, string id)
        {
            if (!File.Exists(path)) return false;
            int holeLife = (id == "potato") ? 60 : (id == "low" ? 120 : 200);
            bool smoke = (id != "potato");
            bool extraParticles = (id == "balanced" || id == "ultra");
            int hitDist = (id == "potato") ? 24 : (id == "low" ? 40 : 64);
            bool scopeLens = (id != "potato");
            bool thermal = (id != "potato");

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceTomlKey(text, "BulletHoleParticleLife", holeLife.ToString(CultureInfo.InvariantCulture));
            text = ReplaceTomlKey(text, "RenderMuzzleSmoke", smoke ? "true" : "false");
            text = ReplaceTomlKey(text, "HitExtraParticleEnable", extraParticles ? "true" : "false");
            text = ReplaceTomlKey(text, "HitParticleMaxDistance", hitDist.ToString(CultureInfo.InvariantCulture));
            text = ReplaceTomlKey(text, "EnableExperimentalScopeLens", scopeLens ? "true" : "false");
            text = ReplaceTomlKey(text, "EnableScopeThermal", thermal ? "true" : "false");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyTaczLights(string path, string id)
        {
            if (!File.Exists(path)) return false;
            bool muzzle = (id != "potato");
            bool trail = (id == "balanced" || id == "ultra");
            string scale = (id == "potato") ? "0.0" : "1.0";

            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceTomlKeyInSection(text, "muzzle_flash", "enabled", muzzle ? "true" : "false");
            text = ReplaceTomlKeyInSection(text, "bullet_trail", "enabled", trail ? "true" : "false");
            text = ReplaceTomlKeyInSection(text, "render", "globalBrightnessScale", scale);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static bool ApplyEnhancedVisuals(string path, string id)
        {
            if (!File.Exists(path)) return false;
            bool weatherOverlays = (id != "potato");
            string text = File.ReadAllText(path, Encoding.UTF8);
            text = ReplaceJsonSectionField(text, "sand", "enabled", weatherOverlays ? "true" : "false");
            text = ReplaceJsonSectionField(text, "rain", "enabled", weatherOverlays ? "true" : "false");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        private static string ReplacePropLine(string text, string key, string value)
        {
            string pattern = @"(?m)^(" + Regex.Escape(key) + @"\s*=\s*).*$";
            if (Regex.IsMatch(text, pattern))
                return Regex.Replace(text, pattern, "${1}" + value);
            return text.TrimEnd() + Environment.NewLine + key + "=" + value + Environment.NewLine;
        }

        private static string ReplaceJsonField(string text, string key, string rawValue)
        {
            string pattern = "(\"" + Regex.Escape(key) + "\"\\s*:\\s*)([^,\\r\\n}]+)";
            return Regex.Replace(text, pattern, "${1}" + rawValue);
        }

        private static string ReplaceJson5Field(string text, string key, string rawValue)
        {
            string pattern = @"(?m)^(\s*" + Regex.Escape(key) + @"\s*:\s*)([^,\r\n}]+)";
            return Regex.Replace(text, pattern, "${1}" + rawValue);
        }

        private static string ReplaceJsonSectionField(string text, string section, string key, string rawValue)
        {
            string pattern = "(\"" + Regex.Escape(section) + "\"\\s*:\\s*\\{\\s*\"" + Regex.Escape(key) + "\"\\s*:\\s*)([^,\\r\\n}]+)";
            return Regex.Replace(text, pattern, "${1}" + rawValue);
        }

        private static string ReplaceTomlKey(string text, string key, string rawValue)
        {
            string pattern = @"(?m)^([ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*)([^\r\n#]+)";
            return Regex.Replace(text, pattern, "${1}" + rawValue);
        }

        private static string ReplaceTomlKeyInSection(string text, string section, string key, string rawValue)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            bool inSection = false;
            string secHeader = "[" + section + "]";
            string keyPattern = @"^([ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*)([^\r\n#]+)";
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    inSection = string.Equals(trimmed, secHeader, StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (inSection && Regex.IsMatch(lines[i], keyPattern))
                {
                    lines[i] = Regex.Replace(lines[i], keyPattern, "${1}" + rawValue);
                    break;
                }
            }
            return string.Join(Environment.NewLine, lines);
        }
    }
}
