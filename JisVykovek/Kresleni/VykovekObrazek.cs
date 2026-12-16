// Nahled a obrazek vypoctoveho nacrtu ulozeneho provedeni vykovku (jen cteni) - JIS018 zalozka Nacrt (VFP VME18PG3)
// a tisk kovarskeho nacrtu (VFP formular VME_NACRT, parametr 'N' / 'NZ' = se zabirackami).
using JISVYK.VykovekUtility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace JISVYK.Kresleni
{
    /// <summary> co se misto vypoctoveho nacrtu zobrazi (VFP VME18PG3 Activate / VME_NACRT_INIT) </summary>
    public enum DruhNacrtu
    {
        /// <summary> provedeni neexistuje </summary>
        Zadny,
        /// <summary> radek '??' - BC zatim nema vykovek </summary>
        Nevytvoren,
        /// <summary> rucne kresleny nacrt (DDF.FDF01 = '90') </summary>
        Rucni,
        /// <summary> kovana tyc (DDA.FDA02 = 'T') - bez modulu </summary>
        Tyc,
        /// <summary> standardni vypoctovy nacrt z modulu </summary>
        Vypoctovy
    }

    /// <summary>
    /// ulozene provedeni vykovku pro prohlidku a tisk: nacteni (Vykovek.Nacti), druh nacrtu, texty misto nacrtu a vykresleni
    /// <br>kazde vykresleni pouziva novy generator - VFP drzel jeden objekt platna, jehoz stav (ModulMinL) zavisel na predchozim nacrtu;
    /// zde plati vzdy ustaleny stav (vice nez 10 modulu = minimalni delka modulu 30)</br>
    /// </summary>
    public class VykovekObrazek
    {
        /// <summary> vyska plochy a obrazku zalozky (VFP VME18 CANVASHEIGHT 500, vypocet jako VME19 540) </summary>
        public const int VyskaNahledu = 500;
        /// <summary> vyska plochy a obrazku kovarskeho nacrtu (VFP VME_NACRT CANVASHEIGHT 570 - misto na zabiracky) </summary>
        public const int VyskaKovarsky = 570;

        public Vykovek Data { get; private set; }
        public DruhNacrtu Druh { get; private set; } = DruhNacrtu.Zadny;
        /// <summary> texty misto nacrtu (rucni nacrt, kovana tyc) - VFP TmpHla.FText1 / FText2 / FTyc </summary>
        public string Text1 { get; private set; } = "";
        public string Text2 { get; private set; } = "";
        /// <summary> provedeni ma ulozene (uzavrene) zabiracky </summary>
        public bool MaZabiracky => Data != null && Data.Zabiracky.Any( z => z.Uzavrena );

        /// <summary> slozka obrazku prvku nacrtu (VFP goa.cPath + "\BMP\") - prvky typu C / 6 generator vykovku nevytvari </summary>
        public string CestaObrazku { get; set; } = "";

        /// <summary>
        /// nacte provedeni fda01; f201 = BC (hlavicka se zakazkou a BC), jinak jen vykres a provedeni
        /// <br>f213 '??' (BC bez vykovku) -> Druh Nevytvoren bez cteni</br>
        /// </summary>
        public static VykovekObrazek Nacti(string f201, string fda01, string f213 = "")
        {
            var o = new VykovekObrazek();
            fda01 = (fda01 ?? "").Trim();
            if ((f213 ?? "").Trim() == "??")
            {
                o.Druh = DruhNacrtu.Nevytvoren;
                return o;
            }
            if (fda01.Length == 0)
                return o;
            o.Data = Vykovek.Nacti( f201, "", fda01, "" );
            if (o.Data == null || o.Data.Hlavicka.FDA01.Length == 0)
            {
                o.Data = null;
                return o;
            }
            o.UrciDruh();
            return o;
        }

        void UrciDruh()
        {
            RidiciUdaje x = Data.Tmx;
            // VFP VME18PG3: rucne kresleny i provedeni bez modulu (DDA.FDA07 = 0 - stara data), VME_NACRT: DDF.FDF01 = '90'
            if (x.FDF01.Trim() == "90" || Data.Moduly.Count == 0)
            {
                Druh = DruhNacrtu.Rucni;
                Text1 = "Rozměry a tvar výkovku jsou uvedeny na zvláštním náčrtu,";
                Text2 = "který je ZHOTOVEN RUČNĚ !";
            }
            else if (JeTyc())
            {
                Druh = DruhNacrtu.Tyc;
                Text1 = "! KOVANÁ TYČ na plné využití ingotu !";
                Text2 = RozmerTyce();
            }
            else
                Druh = DruhNacrtu.Vypoctovy;
        }

        /// <summary> VFP: DDA.FDA02 = 'T' (kovana tyc) - VykovekData FDA02 necte, proto primo z DDA </summary>
        bool JeTyc()
        {
            try
            {
                object o = JisResources.Sources.SpravaDat.Scalar( "SELECT fda02 FROM dda WHERE fda01 = @fda01", new { fda01 = Data.Hlavicka.FDA01 } );
                return Convert.ToString( o ?? "" ).Trim() == "T";
            }
            catch
            {
                return false;
            }
        }

        /// <summary> VFP VME_NACRT_INIT cFTyc: 'Ø A +tp -tm   x   L' nebo 'A +tp -tm   x   B +tp -tm   x   L' (prvni modul DDK) </summary>
        string RozmerTyce()
        {
            Modul m = Data.Moduly.FirstOrDefault();
            if (m == null)
                return "";
            string s;
            if (m.FBk == 0)
                s = $"Ø {Vfp.Str( m.FAk )} +{Vfp.Str( m.FAtp )} -{Vfp.Str( m.FAtm )}";
            else
                s = $"{Vfp.Str( m.FAk )} +{Vfp.Str( m.FAtp )} -{Vfp.Str( m.FAtm )}   x   {Vfp.Str( m.FBk )} +{Vfp.Str( m.FBtp )} -{Vfp.Str( m.FBtm )}";
            return s + $"   x   {Vfp.Str( m.FLk )}";
        }

        /// <summary>
        /// vypoctovy nacrt do bitmapy (sirka 800 bodu, vyska VyskaNahledu nebo VyskaKovarsky) v danem zvetseni; null = neni co kreslit
        /// <br>zabiracky = kreslit ulozene zabiraci koty (VFP VME_NACRT 'NZ' - kovarsky technologicky)</br>
        /// </summary>
        public Bitmap Vykresli(int vyska, bool zabiracky, double zvetseni = 1.0)
        {
            if (Data == null || Druh != DruhNacrtu.Vypoctovy)
                return null;
            List<Prvek> prvky;
            var generator = new VykovekNacrt
            {
                // vypocet pocita s plochou 540 (VME19), kovarsky nacrt s plochou 570 (VME_NACRT)
                VyskaPlatna = vyska > VyskaNahledu ? vyska : 540,
                Zabiracky = zabiracky
            };
            if (Data.Moduly.Count == 0)
            {
                // tvar bez modulu: nazev zatrideni doprostred plochy (VFP VME19_FRM_REFRESH)
                if (Data.Tmx.FDF05.Trim().Length == 0)
                    return null;
                prvky = new List<Prvek>();
                VykovekNacrt.PridejText( prvky, 200, 390, Data.Tmx.FDF05, "4" );
            }
            else
            {
                if (Data.Moduly.Count > 10)
                    generator.ModulMinL = 30;
                if (zabiracky)
                    generator.NastavZabiracky( Data.Zabiracky, Data.ZabirackyModuly );
                List<Modul> kopie = Data.Moduly.Select( m => m.Kopie() ).ToList();
                foreach (Modul m in kopie)
                    m.FColor = 0;
                prvky = generator.Vytvor( kopie, Data.CelkR );
                for (int i = 0; i < kopie.Count; i++)
                    Data.Moduly[ i ].FOzn = kopie[ i ].FOzn;        // oznaceni modulu (D1, N1 ...) pro tabulku rozmeru tisku
            }
            if (prvky == null || prvky.Count == 0)
                return null;
            var kresleni = new VykovekKresleni { Vyska = vyska, CestaObrazku = CestaObrazku };
            return kresleni.Vykresli( generator, prvky, zvetseni );
        }

        [DllImport( "gdi32.dll" )]
        static extern bool DeleteObject(IntPtr hObject);

        /// <summary> GDI+ obrazek -> WPF BitmapSource (zmrazeny); null -> null </summary>
        public static BitmapSource NaBitmapSource(Bitmap bmp)
        {
            if (bmp == null)
                return null;
            IntPtr hb = bmp.GetHbitmap();
            try
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap( hb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions() );
                src.Freeze();
                return src;
            }
            finally
            {
                DeleteObject( hb );
            }
        }
    }
}
