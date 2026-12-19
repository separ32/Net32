using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Net32.UI
{
    public static class FontLoader
    {
        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, [In] ref uint pcFonts);

        private static readonly PrivateFontCollection _pfc = new PrivateFontCollection();
        private static readonly List<IntPtr> _pinnedBuffers = new List<IntPtr>();
        private static FontFamily _vazirFamily;
        private static bool _initialized;

        public static string ActiveFamilyName
        {
            get
            {
                EnsureInitialized();
                return _vazirFamily != null ? _vazirFamily.Name : "Tahoma";
            }
        }

        public static bool IsVazirmatnLoaded
        {
            get
            {
                EnsureInitialized();
                return _vazirFamily != null;
            }
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                LoadEmbeddedFont("Net32.Fonts.Vazirmatn-Regular.ttf");
                LoadEmbeddedFont("Net32.Fonts.Vazirmatn-Bold.ttf");

                if (_pfc.Families != null && _pfc.Families.Length > 0)
                {
                    _vazirFamily = _pfc.Families[0];
                }
            }
            catch
            {
                _vazirFamily = null;
            }
        }

        private static void LoadEmbeddedFont(string resourceName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null) return;
                byte[] data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);

                IntPtr ptr = Marshal.AllocCoTaskMem(data.Length);
                Marshal.Copy(data, 0, ptr, data.Length);
                _pinnedBuffers.Add(ptr);

                // Register for BOTH GDI+ (PrivateFontCollection) AND Win32 GDI (TextRenderer / WinForms controls)
                // Works natively on Windows 7 SP1 through Windows 11 with zero system installation!
                uint dummy = 0;
                AddFontMemResourceEx(ptr, (uint)data.Length, IntPtr.Zero, ref dummy);
                _pfc.AddMemoryFont(ptr, data.Length);
            }
        }

        public static Font CreateFont(float size, FontStyle style)
        {
            EnsureInitialized();
            if (_vazirFamily != null)
            {
                try
                {
                    return new Font(_vazirFamily, size, style, GraphicsUnit.Point);
                }
                catch
                {
                    try { return new Font(_vazirFamily, size, FontStyle.Regular, GraphicsUnit.Point); } catch { }
                }
            }
            return new Font("Tahoma", size, style, GraphicsUnit.Point);
        }
    }
}
