using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JISVYK.Kresleni
{
    /// <summary>
    /// rozmery textu v pixelech jako VFP FONTMETRIC() / TXTWIDTH() (GDI, obrazovka 96 dpi)
    /// <br>VFP libgdi xGN_VyskaTextu (FONTMETRIC 1 = vyska, 4 = vnitrni mezera) a xGN_DelkaTextu (prumerna sirka x TXTWIDTH, +1 px)</br>
    /// </summary>
    internal static class MetrikaPisma
    {
        [StructLayout( LayoutKind.Sequential, CharSet = CharSet.Unicode )]
        struct TEXTMETRICW
        {
            public int tmHeight, tmAscent, tmDescent, tmInternalLeading, tmExternalLeading, tmAveCharWidth, tmMaxCharWidth,
                       tmWeight, tmOverhang, tmDigitizedAspectX, tmDigitizedAspectY;
            public char tmFirstChar, tmLastChar, tmDefaultChar, tmBreakChar;
            public byte tmItalic, tmUnderlined, tmStruckOut, tmPitchAndFamily, tmCharSet;
        }

        [DllImport( "gdi32.dll", CharSet = CharSet.Unicode )]
        static extern bool GetTextMetricsW(IntPtr hdc, out TEXTMETRICW tm);
        [DllImport( "gdi32.dll" )]
        static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport( "gdi32.dll" )]
        static extern bool DeleteObject(IntPtr h);

        static readonly Dictionary<string, (int vyska, int mezera, int prumer)> cache = new Dictionary<string, (int, int, int)>();

        static (int vyska, int mezera, int prumer) Metrika(Font pismo)
        {
            string klic = $"{pismo.Name}|{pismo.SizeInPoints}|{pismo.Style}";
            if (cache.TryGetValue( klic, out var m ))
                return m;
            using (Graphics g = Graphics.FromHwnd( IntPtr.Zero ))
            {
                IntPtr hdc = g.GetHdc();
                IntPtr hf = pismo.ToHfont();
                IntPtr stary = SelectObject( hdc, hf );
                try
                {
                    GetTextMetricsW( hdc, out TEXTMETRICW tm );
                    m = (tm.tmHeight, tm.tmInternalLeading, tm.tmAveCharWidth);
                }
                finally
                {
                    SelectObject( hdc, stary );
                    DeleteObject( hf );
                    g.ReleaseHdc( hdc );
                }
            }
            cache[ klic ] = m;
            return m;
        }

        /// <summary> VFP xGN_VyskaTextu: vyska pisma; jenNadLinkou = bez vnitrni mezery (FONTMETRIC(1) - FONTMETRIC(4)) </summary>
        public static int Vyska(Font pismo, bool jenNadLinkou = false)
        {
            var m = Metrika( pismo );
            return jenNadLinkou ? m.vyska - m.mezera : m.vyska;
        }

        /// <summary> VFP FONTMETRIC(6) - prumerna sirka znaku </summary>
        public static int PrumernaSirka(Font pismo) => Metrika( pismo ).prumer;

        /// <summary> VFP xGN_DelkaTextu: delka textu v pixelech + 1 </summary>
        public static int Delka(string text, Font pismo)
        {
            if (string.IsNullOrEmpty( text ))
                return 1;
            Size s = TextRenderer.MeasureText( text, pismo, new Size( int.MaxValue, int.MaxValue ),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix );
            return s.Width + 1;
        }
    }
}
