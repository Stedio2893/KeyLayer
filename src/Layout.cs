using System;
using System.Collections.Generic;
using System.Drawing;

namespace KeyLayer
{
    /// <summary>One physical key of the drawn keyboard. Coordinates are in key units (1u = one letter key).</summary>
    internal sealed class KeyCap
    {
        public RectangleF R;
        public RectangleF R2 = RectangleF.Empty; // lower part of the ISO Enter key
        public int Scan;
        public int FixedVk;   // non-zero for keys whose VK does not depend on the layout
        public int Vk;        // resolved VK for the current layout
        public string Label;  // what is printed on the key for the chosen keyboard type; null = from the Windows layout
    }

    /// <summary>
    /// The drawn keyboard: function row, main block, navigation cluster and arrows, in ISO (European) or ANSI
    /// (American) shape. Keys are identified by their physical scan code, so the remapping highlights the right key
    /// whatever is printed on it.
    /// </summary>
    internal static class Layout
    {
        public const float Width = 18.25f;
        public const float Height = 6.25f;

        /// <summary>Keyboard types offered in the settings: code (KeyboardType= in the ini) and description.</summary>
        public static readonly string[,] Types =
        {
            { "Auto", "Automatica (dal layout di Windows)" },
            { "IT", "Italiana (ISO)" },
            { "UK", "Inglese UK (ISO)" },
            { "US", "Inglese US (ANSI)" },
            { "DE", "Tedesca (ISO)" },
            { "FR", "Francese (ISO)" },
            { "ES", "Spagnola (ISO)" },
            { "ISO", "ISO, scritte del layout di Windows" },
            { "ANSI", "ANSI, scritte del layout di Windows" },
        };

        public static bool IsValidType(string code)
        {
            for (int i = 0; i < Types.GetLength(0); i++)
                if (string.Equals(Types[i, 0], code, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Canonical spelling of a type code (case as in Types), or "Auto".</summary>
        public static string NormalizeType(string code)
        {
            for (int i = 0; i < Types.GetLength(0); i++)
                if (string.Equals(Types[i, 0], code, StringComparison.OrdinalIgnoreCase)) return Types[i, 0];
            return "Auto";
        }

        /// <summary>ANSI shape for "US" and "ANSI"; with "Auto", when Windows is using the US English layout.</summary>
        public static bool IsAnsi(string type, IntPtr hkl)
        {
            if (type == "US" || type == "ANSI") return true;
            if (type != "Auto") return false;
            return (hkl.ToInt64() & 0xFFFF) == 0x0409;
        }

        // Character keys in scan-code order: ` 1..= | Q..] | A..' | ISO key next to Enter (0x2B) | ISO key left of Z (0x56) | Z../
        static readonly int[] CharScans = BuildCharScans();

        static int[] BuildCharScans()
        {
            var l = new List<int> { 0x29 };
            for (int s = 0x02; s <= 0x0D; s++) l.Add(s);
            for (int s = 0x10; s <= 0x1B; s++) l.Add(s);
            for (int s = 0x1E; s <= 0x28; s++) l.Add(s);
            l.Add(0x2B);
            l.Add(0x56);
            for (int s = 0x2C; s <= 0x35; s++) l.Add(s);
            return l.ToArray();
        }

        // What is printed on the keys, in CharScans order (48 keys). Letters in upper case, like on the key caps.
        static readonly Dictionary<string, string[]> Printed = new Dictionary<string, string[]>
        {
            { "IT", Split("\\ 1 2 3 4 5 6 7 8 9 0 ' Ì  Q W E R T Y U I O P È +  A S D F G H J K L Ò À  Ù <  Z X C V B N M , . -") },
            { "UK", Split("` 1 2 3 4 5 6 7 8 9 0 - =  Q W E R T Y U I O P [ ]  A S D F G H J K L ; '  # \\  Z X C V B N M , . /") },
            { "US", Split("` 1 2 3 4 5 6 7 8 9 0 - =  Q W E R T Y U I O P [ ]  A S D F G H J K L ; '  \\ ·  Z X C V B N M , . /") },
            { "DE", Split("^ 1 2 3 4 5 6 7 8 9 0 ß ´  Q W E R T Z U I O P Ü +  A S D F G H J K L Ö Ä  # <  Y X C V B N M , . -") },
            { "FR", Split("² 1 2 3 4 5 6 7 8 9 0 ) =  A Z E R T Y U I O P ^ $  Q S D F G H J K L M Ù  * <  W X C V B N , ; : !") },
            { "ES", Split("º 1 2 3 4 5 6 7 8 9 0 ' ¡  Q W E R T Y U I O P ` +  A S D F G H J K L Ñ ´  Ç <  Z X C V B N M , . -") },
        };

        static string[] Split(string s)
        {
            string[] a = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (a.Length != 48) throw new InvalidOperationException("Layout table: 48 keys expected, " + a.Length + " found");
            return a;
        }

        static KeyCap Add(List<KeyCap> l, float x, float y, float w, int scan, int vk)
        {
            var k = new KeyCap { R = new RectangleF(x, y, w, 1f), Scan = scan, FixedVk = vk, Vk = vk };
            l.Add(k);
            return k;
        }

        public static List<KeyCap> Build() { return Build(false); }

        /// <summary>ISO: L-shaped Enter, short left Shift with an extra key. ANSI: wide Enter, long left Shift, wide \ key.</summary>
        public static List<KeyCap> Build(bool ansi)
        {
            var l = new List<KeyCap>();

            // Function row
            Add(l, 0, 0, 1, 0x01, 0x1B);
            float[] fx = { 2, 3, 4, 5, 6.5f, 7.5f, 8.5f, 9.5f, 11, 12, 13, 14 };
            int[] fsc = { 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x57, 0x58 };
            for (int i = 0; i < 12; i++) Add(l, fx[i], 0, 1, fsc[i], 0x70 + i);

            // Number row
            float y = 1.25f;
            Add(l, 0, y, 1, 0x29, 0);
            for (int i = 0; i < 12; i++) Add(l, 1 + i, y, 1, 0x02 + i, 0);
            Add(l, 13, y, 2, 0x0E, 0x08);

            // Q row
            y += 1;
            Add(l, 0, y, 1.5f, 0x0F, 0x09);
            for (int i = 0; i < 12; i++) Add(l, 1.5f + i, y, 1, 0x10 + i, 0);
            if (ansi) Add(l, 13.5f, y, 1.5f, 0x2B, 0);
            else
            {
                KeyCap enter = Add(l, 13.5f, y, 1.5f, 0x1C, 0x0D);
                enter.R2 = new RectangleF(13.75f, y + 1, 1.25f, 1f);
            }

            // A row
            y += 1;
            Add(l, 0, y, 1.75f, 0x3A, 0x14);
            for (int i = 0; i < 11; i++) Add(l, 1.75f + i, y, 1, 0x1E + i, 0);
            if (ansi) Add(l, 12.75f, y, 2.25f, 0x1C, 0x0D);
            else Add(l, 12.75f, y, 1, 0x2B, 0);

            // Z row
            y += 1;
            if (ansi) Add(l, 0, y, 2.25f, 0x2A, 0xA0);
            else
            {
                Add(l, 0, y, 1.25f, 0x2A, 0xA0);
                Add(l, 1.25f, y, 1, 0x56, 0);
            }
            for (int i = 0; i < 10; i++) Add(l, 2.25f + i, y, 1, 0x2C + i, 0);
            Add(l, 12.25f, y, 2.75f, 0x36, 0xA1);

            // Bottom row
            y += 1;
            float x = 0;
            int[] bvk = { 0xA2, 0x5B, 0xA4, 0x20, 0xA5, 0x5C, 0x5D, 0xA3 };
            int[] bsc = { 0x1D, 0x5B, 0x38, 0x39, 0x38, 0x5C, 0x5D, 0x1D };
            float[] bw = { 1.25f, 1.25f, 1.25f, 6.25f, 1.25f, 1.25f, 1.25f, 1.25f };
            for (int i = 0; i < bvk.Length; i++) { Add(l, x, y, bw[i], bsc[i], bvk[i]); x += bw[i]; }

            // Navigation cluster + arrows
            float nx = 15.25f;
            Add(l, nx, 0, 1, 0x37, 0x2C);
            Add(l, nx + 1, 0, 1, 0x46, 0x91);
            Add(l, nx + 2, 0, 1, 0x45, 0x13);
            Add(l, nx, 1.25f, 1, 0x52, 0x2D);
            Add(l, nx + 1, 1.25f, 1, 0x47, 0x24);
            Add(l, nx + 2, 1.25f, 1, 0x49, 0x21);
            Add(l, nx, 2.25f, 1, 0x53, 0x2E);
            Add(l, nx + 1, 2.25f, 1, 0x4F, 0x23);
            Add(l, nx + 2, 2.25f, 1, 0x51, 0x22);
            Add(l, nx + 1, 4.25f, 1, 0x48, 0x26);
            Add(l, nx, 5.25f, 1, 0x4B, 0x25);
            Add(l, nx + 1, 5.25f, 1, 0x50, 0x28);
            Add(l, nx + 2, 5.25f, 1, 0x4D, 0x27);

            return l;
        }

        /// <summary>Builds the keyboard for a type (see Types) and the Windows layout in use.</summary>
        public static List<KeyCap> Build(string type, IntPtr hkl)
        {
            type = NormalizeType(type);
            List<KeyCap> keys = Build(IsAnsi(type, hkl));
            Resolve(keys, hkl, type);
            return keys;
        }

        /// <summary>Resolves the VK of character keys for the given keyboard layout (QWERTY, AZERTY, ...).</summary>
        public static void Resolve(List<KeyCap> keys, IntPtr hkl) { Resolve(keys, hkl, "Auto"); }

        /// <summary>
        /// The VK always comes from the Windows layout in use, because that is what the key really produces (and what
        /// the remapping looks for). The printed label comes from the chosen keyboard type, when it has its own.
        /// </summary>
        public static void Resolve(List<KeyCap> keys, IntPtr hkl, string type)
        {
            string[] printed;
            Printed.TryGetValue(NormalizeType(type), out printed);
            foreach (KeyCap k in keys)
            {
                k.Vk = k.FixedVk != 0 ? k.FixedVk : (int)Native.MapVirtualKeyEx((uint)k.Scan, 1 /* MAPVK_VSC_TO_VK */, hkl);
                k.Label = null;
                if (printed != null && k.FixedVk == 0)
                {
                    int i = Array.IndexOf(CharScans, k.Scan);
                    if (i >= 0) k.Label = printed[i];
                }
            }
        }
    }
}
