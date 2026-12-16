using MelonLoader;
using MelonLoader.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: MelonInfo(typeof(SurvivalFarming.SurvivalFarmingMod), "Survival Farming", "0.1.0", "adamboii404")]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace SurvivalFarming
{
    public sealed class SurvivalFarmingMod : MelonMod
    {
        private const double GrowHours = 48.0;
        private const double WaterHours = 24.0;
        private const float Range = 3.8f;
        private readonly Dictionary<string, GameObject> _beds = new();
        private readonly Dictionary<int, string> _colliders = new();
        private readonly List<string> _plantables = new()
        {
            "GEAR_Carrot", "GEAR_Potato", "GEAR_CattailStalk",
            "GEAR_RoseHip", "GEAR_ReishiMushroom", "GEAR_BirchBark",
            "GEAR_BurdockPrepared", "GEAR_OldMansBeardDressing"
        };
        private readonly JsonSerializerOptions _json = new() { WriteIndented = true };
        private FarmState _state = new();
        private string _dataDir = "";
        private string _savePath = "";
        private string _scene = "";
        private string _selected = "GEAR_Carrot";
        private float _nextGrowthTick;
        private float _nextSave;
        private float _messageUntil;
        private string _message = "";
        private bool _ready;

        public override void OnInitializeMelon()
        {
            try
            {
                _dataDir = Path.Combine(MelonEnvironment.UserDataDirectory, "SurvivalFarming");
                Directory.CreateDirectory(_dataDir);
                _savePath = Path.Combine(_dataDir, "garden.json");
                LoadState();
                LoadPlantableItems();
                LoadSelectedPlant();
                _scene = SceneManager.GetActiveScene().name;
                RebuildBeds();
                _ready = true;
                MelonLogger.Msg("Survival Farming loaded. Ctrl + right-click outdoors to collect soil.");
            }
            catch (Exception ex) { MelonLogger.Error("Survival Farming startup failed: " + ex); }
        }

        public override void OnUpdate()
        {
            if (!_ready) return;
            try
            {
                string activeScene = SceneManager.GetActiveScene().name;
                if (!String.Equals(activeScene, _scene, StringComparison.Ordinal))
                {
                    SaveState();
                    ClearBeds();
                    _scene = activeScene;
                    RebuildBeds();
                }

                if (Input.GetKeyDown(KeyCode.F6)) CyclePlant();
                if (Input.GetMouseButtonDown(1)) HandleRightClick();

                if (Time.unscaledTime >= _nextGrowthTick)
                {
                    _nextGrowthTick = Time.unscaledTime + 1f;
                    UpdateGrowth();
                }
                if (Time.unscaledTime >= _nextSave)
                {
                    _nextSave = Time.unscaledTime + 10f;
                    SaveState();
                }
            }
            catch (Exception ex) { MelonLogger.Error("Survival Farming update error: " + ex); }
        }

        public override void OnGUI()
        {
            if (!_ready || IsMenu(_scene)) return;
            int planted = _state.Plots.Count(p => p.Scene == _scene && !String.IsNullOrEmpty(p.Plant));
            int ready = _state.Plots.Count(p => p.Scene == _scene && !String.IsNullOrEmpty(p.Plant) && p.Growth >= GrowHours);
            GUI.Box(new Rect(12, 12, 350, 126), "SURVIVAL FARMING");
            GUI.Label(new Rect(24, 39, 330, 20), "Soil carried: " + _state.Soil);
            GUI.Label(new Rect(24, 59, 330, 20), "Selected plant: " + Nice(_selected) + " (" + CountItem(_selected) + ")");
            GUI.Label(new Rect(24, 79, 330, 20), "Beds: " + _state.Plots.Count(p => p.Scene == _scene) + " | Growing: " + planted + " | Ready: " + ready);
            GUI.Label(new Rect(24, 99, 330, 20), "F6: choose plant | Ctrl + right-click: collect soil");
            if (Time.unscaledTime < _messageUntil) GUI.Box(new Rect(12, 145, 450, 42), _message);
        }

        public override void OnDeinitializeMelon()
        {
            if (_ready) SaveState();
            ClearBeds();
        }

        private void HandleRightClick()
        {
            if (Time.timeScale <= 0f) return;
            Camera camera = GetMainCamera();
            if (camera == null) return;

            Ray ray = camera.ScreenPointToRay(new Vector3(Screen.width * .5f, Screen.height * .5f, 0));
            if (!Physics.Raycast(ray, out RaycastHit hit, Range) || hit.collider == null) return;

            if (_colliders.TryGetValue(hit.collider.GetInstanceID(), out string bedId))
            {
                InteractWithBed(bedId);
                return;
            }

            bool indoor = IsIndoor();
            bool crouched = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!indoor && crouched)
            {
                if (hit.normal.y < .6f || IsNonGround(hit.collider.gameObject))
                {
                    Notify("Aim at outdoor soil or ground.");
                    return;
                }
                _state.Soil++;
                SaveState();
                Notify("Collected 1 soil. Soil carried: " + _state.Soil);
                return;
            }

            if (indoor && hit.normal.y > .6f && _state.Soil > 0)
            {
                PlaceBed(hit.point, hit.normal);
                return;
            }

            if (!indoor) Notify("Crouch with Left Ctrl and right-click outdoor ground to scoop soil.");
            else if (_state.Soil == 0) Notify("Collect soil outdoors before placing a garden bed.");
        }

        private void PlaceBed(Vector3 point, Vector3 normal)
        {
            if (_state.Plots.Any(p => p.Scene == _scene && Vector3.Distance(new Vector3(p.X, p.Y, p.Z), point) < .85f))
            {
                Notify("There is already a garden bed here.");
                return;
            }

            PlotData plot = new()
            {
                Id = Guid.NewGuid().ToString("N"),
                Scene = _scene,
                X = point.x, Y = point.y, Z = point.z,
                NX = normal.x, NY = normal.y, NZ = normal.z,
                LastUpdate = GameHours()
            };
            _state.Soil--;
            _state.Plots.Add(plot);
            CreateBed(plot);
            SaveState();
            Notify("Garden bed placed. F6 selects a carried plant; right-click the bed to sow it.");
        }

        private void InteractWithBed(string id)
        {
            PlotData p = _state.Plots.FirstOrDefault(x => x.Id == id && x.Scene == _scene);
            if (p == null) return;
            double now = GameHours();
            if (now < 0) { Notify("Game clock unavailable; try again in a moment."); return; }
            Advance(p, now);

            if (!String.IsNullOrEmpty(p.Plant) && p.Growth >= GrowHours)
            {
                if (!GiveItem("GEAR_Potato", 3)) { Notify("Could not add potatoes. Check the MelonLoader log."); return; }
                string crop = Nice(p.Plant);
                p.Plant = "";
                p.Growth = 0;
                p.LastWatered = -1;
                p.LastUpdate = now;
                RefreshCrop(p);
                SaveState();
                Notify("Harvested " + crop + ": received 3 potatoes.");
                return;
            }

            if (String.IsNullOrEmpty(p.Plant))
            {
                if (CountItem(_selected) < 1) { Notify("You do not carry " + Nice(_selected) + ". Press F6 to select another plant."); return; }
                if (!TakeItem(_selected, 1)) { Notify("Could not remove the plant item from inventory."); return; }
                p.Plant = _selected;
                p.Growth = 0;
                p.LastWatered = -1;
                p.LastUpdate = now;
                RefreshCrop(p);
                SaveState();
                Notify("Planted " + Nice(_selected) + ". Right-click again to water it.");
                return;
            }

            p.LastWatered = now;
            p.LastUpdate = now;
            RefreshCrop(p);
            SaveState();
            Notify("Watered " + Nice(p.Plant) + ". This watering supports 24 in-game hours of growth.");
        }

        private void UpdateGrowth()
        {
            double now = GameHours();
            if (now < 0) return;
            bool changed = false;
            foreach (PlotData p in _state.Plots.Where(x => x.Scene == _scene && !String.IsNullOrEmpty(x.Plant)))
            {
                double old = p.Growth;
                Advance(p, now);
                if (Math.Abs(p.Growth - old) > .01) { RefreshCrop(p); changed = true; }
            }
            if (changed) SaveState();
        }

        private static void Advance(PlotData p, double now)
        {
            if (String.IsNullOrEmpty(p.Plant)) { p.LastUpdate = now; return; }
            if (p.LastUpdate < 0 || now < p.LastUpdate) { p.LastUpdate = now; return; }
            if (p.LastWatered >= 0)
            {
                double wateredUntil = p.LastWatered + WaterHours;
                p.Growth = Math.Min(GrowHours, p.Growth + Math.Max(0, Math.Min(now, wateredUntil) - p.LastUpdate));
            }
            p.LastUpdate = now;
        }

        private void CyclePlant()
        {
            int start = _plantables.IndexOf(_selected);
            for (int n = 1; n <= _plantables.Count; n++)
            {
                string next = _plantables[(start + n + _plantables.Count) % _plantables.Count];
                if (CountItem(next) > 0) { _selected = next; SaveSelectedPlant(); Notify("Selected plant: " + Nice(next)); return; }
            }
            Notify("No configured plant items in your inventory.");
        }

        private void RebuildBeds()
        {
            foreach (PlotData p in _state.Plots.Where(x => x.Scene == _scene)) CreateBed(p);
        }

        private void CreateBed(PlotData p)
        {
            if (_beds.ContainsKey(p.Id)) return;
            Vector3 normal = new Vector3(p.NX, p.NY, p.NZ);
            if (normal.sqrMagnitude < .01f) normal = Vector3.up;
            normal.Normalize();

            GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "SurvivalFarming_Bed_" + p.Id;
            bed.transform.position = new Vector3(p.X, p.Y, p.Z) + normal * .08f;
            bed.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            bed.transform.localScale = new Vector3(.9f, .14f, .72f);
            Colorize(bed, new Color(.24f, .14f, .08f));
            _beds[p.Id] = bed;
            Collider c = bed.GetComponent<Collider>();
            if (c != null) _colliders[c.GetInstanceID()] = p.Id;
            RefreshCrop(p);
        }

        private void RefreshCrop(PlotData p)
        {
            if (!_beds.TryGetValue(p.Id, out GameObject bed) || bed == null) return;
            Transform old = bed.transform.Find("FarmCrop");
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            if (String.IsNullOrEmpty(p.Plant)) return;

            GameObject crop = new("FarmCrop");
            crop.transform.SetParent(bed.transform, false);
            crop.transform.localPosition = new Vector3(0, .12f, 0);
            float growth = Mathf.Clamp01((float)(p.Growth / GrowHours));
            float height = Mathf.Lerp(.1f, .42f, growth);
            for (int i = -1; i <= 1; i++)
            {
                GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stem.transform.SetParent(crop.transform, false);
                stem.transform.localPosition = new Vector3(i * .2f, height * .45f, 0);
                stem.transform.localScale = new Vector3(.035f, height * .5f, .035f);
                Colorize(stem, new Color(.18f, .34f, .12f));
                RemoveCollider(stem);
                GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                leaf.transform.SetParent(crop.transform, false);
                leaf.transform.localPosition = new Vector3(i * .2f + .07f, height * .75f + .08f, .02f);
                float size = Mathf.Lerp(.035f, .12f, growth);
                leaf.transform.localScale = new Vector3(size * 1.7f, size * .55f, size);
                Colorize(leaf, new Color(.22f, .47f, .18f));
                RemoveCollider(leaf);
            }
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.Destroy(c);
        }

        private static void Colorize(GameObject go, Color color)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
        }

        private void ClearBeds()
        {
            foreach (GameObject bed in _beds.Values) if (bed != null) UnityEngine.Object.Destroy(bed);
            _beds.Clear();
            _colliders.Clear();
        }

        private bool IsIndoor()
        {
            try
            {
                object weather = StaticCall("GameManager", "GetWeatherComponent");
                object result = weather == null ? null : InstanceCall(weather, "IsIndoorEnvironment");
                return result != null && Convert.ToBoolean(result);
            }
            catch { return false; }
        }

        private static bool IsNonGround(GameObject go)
        {
            string name = go.name.ToLowerInvariant();
            if (name.Contains("gear") || name.Contains("wolf") || name.Contains("bear") || name.Contains("deer") ||
                name.Contains("rabbit") || name.Contains("moose") || name.Contains("corpse")) return true;
            return HasComponent(go, "GearItem") || HasComponent(go, "BaseAi");
        }

        private static bool HasComponent(GameObject go, string typeName)
        {
            Type t = FindType(typeName);
            if (t == null) return false;
            try { return go.GetComponent(t) != null; } catch { return false; }
        }

        private double GameHours()
        {
            try
            {
                object clock = StaticCall("GameManager", "GetTimeOfDayComponent");
                object value = clock == null ? null : InstanceCall(clock, "GetHoursPlayedNotPaused");
                return value == null ? -1 : Convert.ToDouble(value);
            }
            catch { return -1; }
        }

        private Camera GetMainCamera()
        {
            try { return StaticCall("GameManager", "GetMainCamera") as Camera ?? Camera.main; }
            catch { return Camera.main; }
        }

        private int CountItem(string gearName)
        {
            try
            {
                object inv = StaticCall("GameManager", "GetInventoryComponent");
                object count = inv == null ? null : InstanceCall(inv, "GetNumGearWithName", gearName);
                return count == null ? 0 : Convert.ToInt32(count);
            }
            catch { return 0; }
        }

        private bool TakeItem(string gearName, int count)
        {
            try
            {
                object inv = StaticCall("GameManager", "GetInventoryComponent");
                if (inv == null || CountItem(gearName) < count) return false;
                MethodInfo m = inv.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Where(x => x.Name == "RemoveGearFromInventory" && x.GetParameters().Length >= 2)
                    .OrderBy(x => x.GetParameters().Length).FirstOrDefault();
                if (m == null) return false;
                ParameterInfo[] ps = m.GetParameters();
                object[] args = new object[ps.Length];
                args[0] = gearName;
                args[1] = count;
                for (int i = 2; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : Type.Missing;
                int before = CountItem(gearName);
                m.Invoke(inv, args);
                return CountItem(gearName) <= before - count;
            }
            catch (Exception ex) { MelonLogger.Error("Inventory removal failed: " + ex.Message); return false; }
        }

        private bool GiveItem(string gearName, int count)
        {
            try
            {
                Type gearType = FindType("GearItem");
                object inv = StaticCall("GameManager", "GetInventoryComponent");
                MethodInfo make = gearType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                    .FirstOrDefault(x => x.Name == "InstantiateGearItem" && x.GetParameters().Length == 1);
                MethodInfo add = inv?.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Where(x => x.Name == "AddGear" && x.GetParameters().Length >= 1)
                    .OrderBy(x => x.GetParameters().Length).FirstOrDefault();
                if (make == null || add == null || inv == null) return false;
                for (int i = 0; i < count; i++)
                {
                    object item = make.Invoke(null, new object[] { gearName });
                    if (item == null) return false;
                    ParameterInfo[] ps = add.GetParameters();
                    object[] args = new object[ps.Length];
                    args[0] = item;
                    for (int j = 1; j < ps.Length; j++) args[j] = ps[j].HasDefaultValue ? ps[j].DefaultValue : Type.Missing;
                    add.Invoke(inv, args);
                }
                return true;
            }
            catch (Exception ex) { MelonLogger.Error("Inventory item creation failed: " + ex.Message); return false; }
        }

        private void LoadState()
        {
            if (!File.Exists(_savePath)) { _state = new FarmState(); SaveState(); return; }
            try { _state = JsonSerializer.Deserialize<FarmState>(File.ReadAllText(_savePath), _json) ?? new FarmState(); }
            catch (Exception ex) { MelonLogger.Warning("Garden save could not be loaded: " + ex.Message); _state = new FarmState(); }
            if (_state.Plots == null) _state.Plots = new List<PlotData>();
        }

        private void SaveState()
        {
            if (String.IsNullOrEmpty(_savePath)) return;
            try { string temp = _savePath + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(_state, _json)); File.Copy(temp, _savePath, true); File.Delete(temp); }
            catch (Exception ex) { MelonLogger.Error("Garden save failed: " + ex.Message); }
        }

        private void LoadSelectedPlant()
        {
            string path = Path.Combine(_dataDir, "settings.json");
            try { if (File.Exists(path)) _selected = JsonSerializer.Deserialize<PlantSettings>(File.ReadAllText(path))?.Selected ?? _selected; }
            catch { }
            if (!_plantables.Contains(_selected)) _selected = _plantables[0];
        }

        private void LoadPlantableItems()
        {
            string path = Path.Combine(_dataDir, "plantable-items.txt");
            try
            {
                if (!File.Exists(path)) File.WriteAllLines(path, _plantables);
                foreach (string line in File.ReadAllLines(path))
                {
                    string id = line.Trim();
                    if (String.IsNullOrWhiteSpace(id) || id.StartsWith("#")) continue;
                    if (!_plantables.Contains(id, StringComparer.OrdinalIgnoreCase)) _plantables.Add(id);
                }
            }
            catch (Exception ex) { MelonLogger.Warning("Plantable item list could not be loaded: " + ex.Message); }
        }

        private void SaveSelectedPlant()
        {
            try { File.WriteAllText(Path.Combine(_dataDir, "settings.json"), JsonSerializer.Serialize(new PlantSettings { Selected = _selected }, _json)); }
            catch (Exception ex) { MelonLogger.Warning("Settings save failed: " + ex.Message); }
        }

        private void Notify(string text)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + 4.5f;
            MelonLogger.Msg("[Survival Farming] " + text);
        }

        private static bool IsMenu(string scene)
        {
            string s = (scene ?? "").ToLowerInvariant();
            return s.Contains("menu") || s.Contains("boot") || s.Contains("empty") || s.Contains("loading");
        }

        private static string Nice(string id)
            => String.IsNullOrEmpty(id) ? "None" : id.Replace("GEAR_", "").Replace('_', ' ');

        private static Type FindType(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type t = a.GetType(name) ?? a.GetTypes().FirstOrDefault(x => x.Name == name);
                    if (t != null) return t;
                }
                catch (ReflectionTypeLoadException ex)
                {
                    Type t = ex.Types?.FirstOrDefault(x => x != null && x.Name == name);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        private static object StaticCall(string typeName, string methodName, params object[] args)
        {
            Type t = FindType(typeName);
            MethodInfo m = t?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(x => x.Name == methodName && x.GetParameters().Length == args.Length);
            return m?.Invoke(null, args);
        }

        private static object InstanceCall(object target, string methodName, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(x => x.Name == methodName && x.GetParameters().Length == args.Length);
            return m?.Invoke(target, args);
        }
    }

    internal sealed class FarmState
    {
        public int Soil { get; set; }
        public List<PlotData> Plots { get; set; } = new();
    }

    internal sealed class PlantSettings
    {
        public string Selected { get; set; } = "GEAR_Carrot";
    }

    internal sealed class PlotData
    {
        public string Id { get; set; } = "";
        public string Scene { get; set; } = "";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float NX { get; set; }
        public float NY { get; set; } = 1;
        public float NZ { get; set; }
        public string Plant { get; set; } = "";
        public double Growth { get; set; }
        public double LastWatered { get; set; } = -1;
        public double LastUpdate { get; set; } = -1;
    }
}
