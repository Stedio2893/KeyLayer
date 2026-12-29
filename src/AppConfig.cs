using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using System.Windows.Forms;

namespace KeyLayer
{
    /// <summary>A named set of remappings. Keys are source VKs, optionally with KeyNames.SrcShift / SrcCtrl.</summary>
    internal sealed class Profile
    {
        public string Name;
        public readonly Dictionary<int, Mapping> Remap = new Dictionary<int, Mapping>();
        /// <summary>Optional switcher of this profile (0 = none): activates it directly, whatever profile is selected.</summary>
        public int KeyVk;
        public ActivationMode KeyMode = ActivationMode.Hold;
        public Profile(string name) { Name = name; }
    }

    /// <summary>Ready-made profiles that can be loaded from the settings window.</summary>
    internal static class ProfileTemplates
    {
        public const string Ijkl = "Navigazione IJKL";
        public const string Vim = "Vim";

        public static readonly string[] Names = { Vim, Ijkl };

        public static string Description(string name)
        {
            if (name == Vim) return "Vim (hjkl, w/b, gg/G, x, u, dd, yy, p, i/a/o…)";
            if (name == Ijkl) return "Navigazione IJKL (frecce, U/O pagina, N/M inizio/fine)";
            return name;
        }

        static readonly string[] IjklLines =
        {
            "I=Up", "J=Left", "K=Down", "L=Right",
            "U=PageUp", "O=PageDown", "N=Home", "M=End",
        };

        // Vim "normal mode" approximated with Windows editing keys. The layer is normal mode;
        // i / a / o / A / I / O switch the layer off, i.e. go back to typing ("insert mode").
        static readonly string[] VimLines =
        {
            // movement
            "H=Left", "J=Down", "K=Up", "L=Right",
            "W=Ctrl+Right | par→", "E=Ctrl+Right | par→", "B=Ctrl+Left | ←par",
            "0=Home | inizio", "Shift+4=End | fine",
            "G=Ctrl+Home | doc↑", "Shift+G=Ctrl+End | doc↓",
            "Ctrl+F=PageDown | pag↓", "Ctrl+B=PageUp | pag↑", "Ctrl+D=PageDown | pag↓", "Ctrl+U=PageUp | pag↑",
            // editing
            "X=Delete | canc", "Shift+X=Backspace | bksp",
            "U=Ctrl+Z | undo", "Ctrl+R=Ctrl+Y | redo",
            "D=Home, Shift+Down, Ctrl+X | taglia", "Shift+D=Shift+End, Delete | canc→",
            "Y=Home, Shift+Down, Ctrl+C, Left | copia",
            "P=Down, Home, Ctrl+V | inc↓", "Shift+P=Home, Ctrl+V | inc↑",
            "V=Home, Shift+End | riga",
            // search (/ is Shift+7 on the Italian layout)
            "Shift+7=Ctrl+F | cerca", "N=F3 | succ", "Shift+N=Shift+F3 | prec",
            // back to typing
            "I=LayerOff | ins", "A=Right, LayerOff | app",
            "Shift+I=Home, LayerOff | ←ins", "Shift+A=End, LayerOff | ins→",
            "O=End, Enter, LayerOff | riga↓", "Shift+O=Home, Enter, Up, LayerOff | riga↑",
            "Shift+C=Shift+End, Delete, LayerOff | camb→",
        };

        public static Profile Build(string name)
        {
            var p = new Profile(name);
            string[] lines = name == Vim ? VimLines : IjklLines;
            foreach (string line in lines)
            {
                int eq = line.IndexOf('=');
                int src;
                Mapping m = Mapping.Parse(line.Substring(eq + 1));
                if (m != null && KeyNames.TryParseSource(line.Substring(0, eq).Trim(), out src)) p.Remap[src] = m;
            }
            return p;
        }
    }

    /// <summary>Settings stored in KeyLayer.ini next to the executable (portable).</summary>
    internal sealed class AppConfig
    {
        public const string DefaultProfileName = "Personale";

        public readonly List<Profile> Profiles = new List<Profile>();
        /// <summary>The profile shown (and edited) in the settings window. It does not decide what the keys activate.</summary>
        public string ActiveProfileName = DefaultProfileName;
        public int Opacity = 90;          // %
        public int Scale = 100;           // %
        public string Position = "Auto";
        // Layer 1: always set. Layer 2: optional (0 = none). Each key activates its own profile.
        public int ToggleVk = 0xA1;       // right Shift
        public ActivationMode Mode = ActivationMode.DoubleTap;
        public string ToggleProfileName;  // null = the profile shown in the settings (files from before 1.4)
        public int Toggle2Vk;
        public ActivationMode Mode2 = ActivationMode.Hold;
        public string Toggle2ProfileName;
        public int DoubleTapMs = 400;
        public bool DisableStickyKeys = true;
        public int MouseSlowdown = 50;    // % slower pointer while the layer is on (0 = off)
        public bool BlockUnmapped = true; // layer on: keys that are not remapped do not reach the apps
        public string KeyboardType = "Auto"; // drawn keyboard: Auto, IT, UK, US, DE, FR, ES, ISO, ANSI (see Layout.Types)
        public bool Existed;

        public Profile Active
        {
            get
            {
                Profile p = Find(ActiveProfileName);
                if (p == null)
                {
                    if (Profiles.Count == 0) Profiles.Add(new Profile(DefaultProfileName));
                    p = Profiles[0];
                    ActiveProfileName = p.Name;
                }
                return p;
            }
        }

        /// <summary>Remappings of the active profile.</summary>
        public Dictionary<int, Mapping> Remap { get { return Active.Remap; } }

        /// <summary>The profile activated by the layer 1 key.</summary>
        public Profile Layer1Profile
        {
            get { return (ToggleProfileName != null ? Find(ToggleProfileName) : null) ?? Active; }
        }

        /// <summary>The profile activated by the layer 2 key (meaningful only when Toggle2Vk != 0).</summary>
        public Profile Layer2Profile
        {
            get { return (Toggle2ProfileName != null ? Find(Toggle2ProfileName) : null) ?? Active; }
        }

        /// <summary>Is there a working layer 2 key?</summary>
        public bool HasLayer2 { get { return Toggle2Vk != 0 && Toggle2Vk != ToggleVk; } }

        /// <summary>Renames a profile, and the layer keys follow it.</summary>
        public void RenameProfile(Profile p, string name)
        {
            string old = p.Name;
            p.Name = name;
            if (string.Equals(ToggleProfileName, old, StringComparison.OrdinalIgnoreCase)) ToggleProfileName = name;
            if (string.Equals(Toggle2ProfileName, old, StringComparison.OrdinalIgnoreCase)) Toggle2ProfileName = name;
            if (string.Equals(ActiveProfileName, old, StringComparison.OrdinalIgnoreCase)) ActiveProfileName = name;
        }

        /// <summary>Deletes a profile (never the last one); a layer key that used it moves to the first profile left.</summary>
        public void RemoveProfile(Profile p)
        {
            if (Profiles.Count <= 1) return;
            Profile l1 = Layer1Profile, l2 = Layer2Profile;
            Profiles.Remove(p);
            Profile first = Profiles[0];
            ToggleProfileName = (l1 == p ? first : l1).Name;
            Toggle2ProfileName = (l2 == p ? first : l2).Name;
            if (Find(ActiveProfileName) == null) ActiveProfileName = first.Name;
        }

        public Profile Find(string name)
        {
            foreach (Profile p in Profiles)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        /// <summary>Loads a ready-made profile: replaces a profile with the same name, or adds it. Makes it active.</summary>
        public Profile LoadTemplate(string templateName)
        {
            Profile fresh = ProfileTemplates.Build(templateName);
            fresh.Remap.Remove(ToggleVk);
            if (Toggle2Vk != 0) fresh.Remap.Remove(Toggle2Vk);
            Profile existing = Find(templateName);
            if (existing != null)
            {
                fresh.KeyVk = existing.KeyVk;     // restoring the mappings keeps the profile's own switcher
                fresh.KeyMode = existing.KeyMode;
                Profiles[Profiles.IndexOf(existing)] = fresh;
            }
            else Profiles.Add(fresh);
            ActiveProfileName = fresh.Name;
            return fresh;
        }

        public static bool IsValidProfileName(string name)
        {
            return !string.IsNullOrEmpty(name) && name.Trim().Length > 0 && name.IndexOfAny(new[] { '[', ']', '=', ';', '#' }) < 0;
        }

        /// <summary>"Tocca due volte Shift destro" etc., for hints and notifications.</summary>
        public string GestureText()
        {
            return GestureText(ToggleVk, Mode);
        }

        public static string GestureText(int vk, ActivationMode mode)
        {
            string key = ToggleName(vk);
            switch (mode)
            {
                case ActivationMode.SingleTap: return "tocca " + key;
                case ActivationMode.Hold: return "tieni premuto " + key;
                default: return "tocca due volte " + key;
            }
        }

        /// <summary>The gestures of the profiles that have their own switcher, e.g. "Vim: tieni premuto F9".</summary>
        public List<string> ProfileGestures()
        {
            var l = new List<string>();
            foreach (Profile p in Profiles)
                if (p.KeyVk != 0 && p.KeyVk != ToggleVk && !(HasLayer2 && p.KeyVk == Toggle2Vk))
                    l.Add(p.Name + ": " + GestureText(p.KeyVk, p.KeyMode));
            return l;
        }

        /// <summary>Every way to switch a layer on, e.g. "ProfWASD: tieni premuto Invio", "Personale: tieni premuto Bloc Maiusc".</summary>
        public List<string> AllGestures()
        {
            var l = new List<string> { Layer1Profile.Name + ": " + GestureText() };
            if (HasLayer2) l.Add(Layer2Profile.Name + ": " + GestureText(Toggle2Vk, Mode2));
            l.AddRange(ProfileGestures());
            return l;
        }

        public static string ModeName(ActivationMode m)
        {
            switch (m)
            {
                case ActivationMode.SingleTap: return "Tocco singolo (attiva / disattiva)";
                case ActivationMode.Hold: return "Tieni premuto (attivo finché lo tieni)";
                default: return "Doppio tocco (attiva / disattiva)";
            }
        }

        public static string ModeShortName(ActivationMode m)
        {
            switch (m)
            {
                case ActivationMode.SingleTap: return "tocco singolo";
                case ActivationMode.Hold: return "tieni premuto";
                default: return "doppio tocco";
            }
        }

        /// <summary>Keys offered as switchers; any other key can be captured with «Altro tasto…».</summary>
        public static int[] ToggleChoices
        {
            get
            {
                var l = new List<int> { 0xA1, 0xA3, 0x14, 0x5D, 0x91, 0x13, 0x2D };
                for (int f = 0x70; f <= 0x87; f++) l.Add(f); // F1-F24
                return l.ToArray();
            }
        }

        public static string ToggleName(int vk)
        {
            switch (vk)
            {
                case 0xA0: return "Shift sinistro";
                case 0xA1: return "Shift destro";
                case 0xA2: return "Ctrl sinistro";
                case 0xA3: return "Ctrl destro";
                case 0x5D: return "Menu contestuale";
                case 0x91: return "Bloc Scorr";
                case 0x13: return "Pausa";
                case 0x14: return "Bloc Maiusc";
                case 0x2D: return "Ins";
                case 0x0D: return "Invio";
            }
            return KeyNames.Name(vk);
        }

        /// <summary>Profile (other than the one given) whose own switcher is vk, or null.</summary>
        public Profile SwitcherOwner(int vk, Profile except)
        {
            if (vk == 0) return null;
            foreach (Profile p in Profiles)
                if (p != except && p.KeyVk == vk) return p;
            return null;
        }

        /// <summary>Is vk a switcher (layer 1, layer 2 or a profile's own key)? Switchers cannot be remapped.</summary>
        public bool IsSwitcher(int vk)
        {
            return vk != 0 && (vk == ToggleVk || vk == Toggle2Vk || SwitcherOwner(vk, null) != null);
        }

        /// <summary>The layer keys are never remapped, in any profile.</summary>
        public void RemoveSwitcherMappings()
        {
            foreach (Profile p in Profiles)
            {
                p.Remap.Remove(ToggleVk);
                if (Toggle2Vk != 0) p.Remap.Remove(Toggle2Vk);
            }
        }

        static bool TryParseMode(string val, out ActivationMode m)
        {
            m = ActivationMode.DoubleTap;
            if (val.Equals("SingleTap", StringComparison.OrdinalIgnoreCase)) m = ActivationMode.SingleTap;
            else if (val.Equals("Hold", StringComparison.OrdinalIgnoreCase)) m = ActivationMode.Hold;
            else if (!val.Equals("DoubleTap", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "KeyLayer.ini"); }
        }

        static int ParseInt(string s, int def, int min, int max)
        {
            int v;
            if (!int.TryParse(s, out v)) return def;
            return Math.Max(min, Math.Min(max, v));
        }

        public static AppConfig Load()
        {
            var c = new AppConfig();
            if (!File.Exists(FilePath))
            {
                Profile first = ProfileTemplates.Build(ProfileTemplates.Ijkl);
                first.Name = DefaultProfileName;
                c.Profiles.Add(first);
                c.ToggleProfileName = c.Toggle2ProfileName = DefaultProfileName;
                return c;
            }
            c.Existed = true;
            bool layer2Set = false;
            string section = "";
            Profile current = null;
            foreach (string raw in ReadLines())
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    string name = line.Substring(1, line.Length - 2).Trim();
                    section = name.ToLowerInvariant();
                    current = null;
                    if (section == "remap") current = c.GetOrAdd(DefaultProfileName);           // pre-profile files
                    else if (section.StartsWith("profile:")) current = c.GetOrAdd(name.Substring(8).Trim());
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                if (section == "settings")
                {
                    switch (key.ToLowerInvariant())
                    {
                        case "opacity": c.Opacity = ParseInt(val, 90, 20, 100); break;
                        case "scale": c.Scale = ParseInt(val, 100, 50, 250); break;
                        case "position": c.Position = val; break;
                        case "profile": c.ActiveProfileName = val; break;
                        case "activationmode":
                            ActivationMode am;
                            c.Mode = TryParseMode(val, out am) ? am : ActivationMode.DoubleTap;
                            break;
                        case "doubletapms": c.DoubleTapMs = ParseInt(val, 400, 150, 1000); break;
                        case "mouseslowdown": c.MouseSlowdown = ParseInt(val, 50, 0, 90); break;
                        case "keyboardtype": c.KeyboardType = Layout.NormalizeType(val); break;
                        case "blockunmapped": c.BlockUnmapped = !(val == "0" || val.Equals("false", StringComparison.OrdinalIgnoreCase)); break;
                        case "disablestickykeys": c.DisableStickyKeys = !(val == "0" || val.Equals("false", StringComparison.OrdinalIgnoreCase)); break;
                        case "togglekey":
                            int t;
                            if (KeyNames.TryParse(val, out t) && t > 0 && t < 0x100) c.ToggleVk = t;
                            break;
                        case "toggleprofile": c.ToggleProfileName = val; break;
                        case "togglekey2":
                            int t2;
                            c.Toggle2Vk = KeyNames.TryParse(val, out t2) && t2 > 0 && t2 < 0x100 ? t2 : 0;
                            layer2Set = true;
                            break;
                        case "activationmode2":
                            ActivationMode am2;
                            c.Mode2 = TryParseMode(val, out am2) ? am2 : ActivationMode.Hold;
                            break;
                        case "toggleprofile2": c.Toggle2ProfileName = val; break;
                    }
                }
                else if (current != null && key.StartsWith("@"))
                {
                    // the profile's own switcher:  @Key=F9   @Mode=Hold
                    if (key.Equals("@Key", StringComparison.OrdinalIgnoreCase))
                    {
                        int kv;
                        current.KeyVk = KeyNames.TryParse(val, out kv) && kv > 0 && kv < 0x100 ? kv : 0;
                    }
                    else if (key.Equals("@Mode", StringComparison.OrdinalIgnoreCase))
                    {
                        ActivationMode km;
                        if (TryParseMode(val, out km)) current.KeyMode = km;
                    }
                }
                else if (current != null)
                {
                    int src;
                    Mapping m = Mapping.Parse(val);
                    if (m != null && KeyNames.TryParseSource(key, out src)) current.Remap[src] = m;
                }
            }
            if (c.Profiles.Count == 0) c.Profiles.Add(new Profile(DefaultProfileName));
            if (c.Find(c.ActiveProfileName) == null) c.ActiveProfileName = c.Profiles[0].Name;
            // Before 1.4 the main key served the profile selected in the settings.
            if (c.ToggleProfileName == null || c.Find(c.ToggleProfileName) == null) c.ToggleProfileName = c.ActiveProfileName;
            if (c.Toggle2Vk == c.ToggleVk) c.Toggle2Vk = 0;
            // Before 1.4 a second key was a profile's own key («Tasto proprio»): the first one becomes the layer 2 key.
            if (!layer2Set)
                foreach (Profile p in c.Profiles)
                    if (p.KeyVk != 0 && p.KeyVk != c.ToggleVk)
                    {
                        c.Toggle2Vk = p.KeyVk;
                        c.Mode2 = p.KeyMode;
                        c.Toggle2ProfileName = p.Name;
                        p.KeyVk = 0;
                        break;
                    }
            if (c.Toggle2ProfileName == null || c.Find(c.Toggle2ProfileName) == null) c.Toggle2ProfileName = c.Profiles[0].Name;
            c.ToggleProfileName = c.Find(c.ToggleProfileName).Name;   // the spelling of the profile's own name
            c.Toggle2ProfileName = c.Find(c.Toggle2ProfileName).Name;
            c.RemoveSwitcherMappings();
            // one key, one switcher: the layer keys win, then the first profile that claims it
            var claimed = new HashSet<int> { c.ToggleVk };
            if (c.Toggle2Vk != 0) claimed.Add(c.Toggle2Vk);
            foreach (Profile p in c.Profiles)
                if (p.KeyVk != 0 && !claimed.Add(p.KeyVk)) p.KeyVk = 0;
            return c;
        }

        /// <summary>The configuration exists but cannot be read.</summary>
        public sealed class UnreadableException : Exception
        {
            public UnreadableException(Exception inner) : base(inner.Message, inner) { }
        }

        /// <summary>The file may be busy for a moment (antivirus, cloud sync, an editor): try for a second, then give up.</summary>
        static string[] ReadLines()
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllLines(FilePath, Encoding.UTF8); }
                catch (UnauthorizedAccessException ex) { throw new UnreadableException(ex); }
                catch (IOException ex) { if (attempt >= 10) throw new UnreadableException(ex); }
                System.Threading.Thread.Sleep(100);
            }
        }

        /// <summary>
        /// Writes a temporary file and swaps it in, so a full disk, a crash or an unplugged USB stick halfway through
        /// cannot leave an empty or truncated configuration.
        /// </summary>
        static void WriteSafely(string text)
        {
            var enc = new UTF8Encoding(false);
            string tmp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(tmp, text, enc);
                if (!File.Exists(FilePath)) { File.Move(tmp, FilePath); return; }
                try { File.Replace(tmp, FilePath, null); }
                catch (PlatformNotSupportedException) { File.Copy(tmp, FilePath, true); }
                catch (IOException) { File.Copy(tmp, FilePath, true); } // file systems without an atomic replace
            }
            finally
            {
                try { File.Delete(tmp); } catch (Exception) { }
            }
        }

        Profile GetOrAdd(string name)
        {
            Profile p = Find(name);
            if (p == null) { p = new Profile(name); Profiles.Add(p); }
            return p;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("; KeyLayer - configurazione (si puo' modificare anche a mano, con l'app chiusa)");
            sb.AppendLine("; Ogni [Profile:Nome] contiene le rimappature di un profilo; Profile= sceglie quello attivo.");
            sb.AppendLine("; Riga:  Tasto=Destinazione   es.  I=Up   Shift+G=Ctrl+End   Q=None (disattiva)");
            sb.AppendLine(";   Tasto con varianti:  Shift+X, Ctrl+F (valgono solo con quel modificatore premuto)");
            sb.AppendLine(";   Sequenza ed etichetta:  D=Home, Shift+Down, Ctrl+X | dd     O=End, Enter, LayerOff | o");
            sb.AppendLine(";   LayerOff = disattiva il layer (come tornare in insert mode in Vim)");
            sb.AppendLine(";   MoveOverlay = sposta l'overlay sul lato successivo dello schermo (sopra, destra, sotto, sinistra)");
            sb.AppendLine(";   @Key=F9 e @Mode=Hold|DoubleTap|SingleTap: tasto proprio del profilo (lo attiva direttamente)");
            sb.AppendLine("; Nomi: A-Z, 0-9, F1-F24, Up, Down, Left, Right, Home, End, PageUp, PageDown, Insert, Delete,");
            sb.AppendLine(";       Backspace, Enter, Escape, Tab, Space, LShift, RShift, LCtrl, RCtrl, LAlt, RAlt, LWin, Apps,");
            sb.AppendLine(";       CapsLock, VolumeUp, VolumeDown, VolumeMute, MediaPlayPause, MediaNext, MediaPrev, OEM_1..OEM_102, VK_xx");
            sb.AppendLine();
            sb.AppendLine("[Settings]");
            sb.AppendLine("; Profile: il profilo mostrato nelle impostazioni");
            sb.AppendLine("Profile=" + Active.Name);
            sb.AppendLine("; Layer 1: tasto, modalita' (DoubleTap | Hold | SingleTap) e profilo che attiva");
            sb.AppendLine("ToggleKey=" + KeyNames.Name(ToggleVk));
            sb.AppendLine("ActivationMode=" + Mode);
            sb.AppendLine("ToggleProfile=" + Layer1Profile.Name);
            sb.AppendLine("; Layer 2 (facoltativo, ToggleKey2=None per non usarlo): un secondo tasto con il suo profilo");
            sb.AppendLine("ToggleKey2=" + (Toggle2Vk != 0 ? KeyNames.Name(Toggle2Vk) : "None"));
            sb.AppendLine("ActivationMode2=" + Mode2);
            sb.AppendLine("ToggleProfile2=" + Layer2Profile.Name);
            sb.AppendLine("DoubleTapMs=" + DoubleTapMs);
            sb.AppendLine("DisableStickyKeys=" + (DisableStickyKeys ? "1" : "0"));
            sb.AppendLine("; MouseSlowdown: puntatore piu' lento del N% mentre il layer e' attivo (0 = velocita' normale)");
            sb.AppendLine("MouseSlowdown=" + MouseSlowdown);
            sb.AppendLine("; BlockUnmapped: 1 = con il layer attivo i tasti non rimappati sono bloccati (e diventano rossi), 0 = funzionano normalmente");
            sb.AppendLine("BlockUnmapped=" + (BlockUnmapped ? "1" : "0"));
            sb.AppendLine("; KeyboardType: tastiera disegnata. Auto | IT | UK | US | DE | FR | ES (forma e scritte) | ISO | ANSI (solo forma)");
            sb.AppendLine("KeyboardType=" + KeyboardType);
            sb.AppendLine("Opacity=" + Opacity);
            sb.AppendLine("Scale=" + Scale);
            sb.AppendLine("; Position: Auto | BottomCenter | BottomLeft | BottomRight | TopCenter | TopLeft | TopRight | Center | LeftCenter | RightCenter");
            sb.AppendLine("Position=" + Position);
            foreach (Profile p in Profiles)
            {
                sb.AppendLine();
                sb.AppendLine("[Profile:" + p.Name + "]");
                if (p.KeyVk != 0)
                {
                    sb.AppendLine("@Key=" + KeyNames.Name(p.KeyVk));
                    sb.AppendLine("@Mode=" + p.KeyMode);
                }
                foreach (var kv in p.Remap.OrderBy(x => KeyNames.Name(x.Key & 0xFFFF), StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Key))
                    sb.AppendLine(KeyNames.SourceName(kv.Key) + "=" + kv.Value.ToConfig());
            }
            WriteSafely(sb.ToString());
        }
    }

    /// <summary>Optional "start with Windows" (HKCU Run key). Off unless the user enables it.</summary>
    internal static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "KeyLayer";

        static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" /autostart"; }
        }

        public static bool IsEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(ValueName) != null;
        }

        public static void Set(bool enabled)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) k.SetValue(ValueName, Command);
                else k.DeleteValue(ValueName, false);
            }
        }

        /// <summary>
        /// If autostart is on but the portable folder was moved (the registered exe is gone), point it to the current
        /// location. A second copy started from elsewhere (e.g. a USB stick) must not take the entry over.
        /// </summary>
        public static void RefreshPath()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                string cur = k.GetValue(ValueName) as string;
                if (cur == null || cur == Command) return;
                string exe = RegisteredExe(cur);
                if (exe != null && File.Exists(exe)) return;
                k.SetValue(ValueName, Command);
            }
        }

        /// <summary>The exe path of a Run command line: "C:\...\KeyLayer.exe" /autostart → C:\...\KeyLayer.exe</summary>
        static string RegisteredExe(string command)
        {
            command = command.Trim();
            if (command.StartsWith("\""))
            {
                int end = command.IndexOf('"', 1);
                return end > 1 ? command.Substring(1, end - 1) : null;
            }
            int sp = command.IndexOf(' ');
            return sp > 0 ? command.Substring(0, sp) : command;
        }
    }
}
