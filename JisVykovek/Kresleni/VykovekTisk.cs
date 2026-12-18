// Tisk vykovku - VFP VME19_PRINT -> sestava REPGN (VME_NACRT_TMPHLA zahlavi, VME_NACRT_TMPROZM rozmery, JPG nacrtu).
// Vlastni tisk (bez rdlc, jako JISNACRT NacrtTisk): A4 na vysku - zahlavi, nacrt, tabulka rozmeru modulu a nakovku, paticka.
// C# oproti VFP: VME19_PRINT volal TMPHLA s prazdnymi parametry - potrebna hmotnost, pripravek a material zustaly prazdne;
// zde se doplni z vykovku (F1928, FDA52/53) a z BC (material D2.F250 -> DM1).
using JISVYK.VykovekUtility;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Printing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace JISVYK.Kresleni
{
    /// <summary> radek tabulky rozmeru - VFP cursor TmpRozm (VME_NACRT_TMPROZM) </summary>
    public class RadekRozmeru
    {
        public string FOzn { get; set; } = "";
        public string FAt { get; set; } = "";
        public string FBt { get; set; } = "";
        public string FAc { get; set; } = "";
        public string FBc { get; set; } = "";
        public string FLc { get; set; } = "";
        public string FNak { get; set; } = "";
        public string FNakPocet { get; set; } = "";
        public string FNakA { get; set; } = "";
        public string FNakB { get; set; } = "";
        public string FNakL { get; set; } = "";
        public string FNakHm { get; set; } = "";
        public string FSort { get; set; } = "";
    }

    public static class VykovekTisk
    {
        /// <summary> zvetseni obrazku nacrtu pro tisk (800 x 500 -> 2400 x 1500 bodu) </summary>
        public const double ZvetseniTisku = 3.0;

        /// <summary>
        /// VFP VME_NACRT_TMPROZM - rozmery modulu (tolerance, ciste rozmery), celkovy prumer Da (je-li), celkova delka L / H, nakovky az nakonec
        /// </summary>
        public static List<RadekRozmeru> Rozmery(VykovekUtility.Vykovek v)
        {
            var l = new List<RadekRozmeru>();
            if (v == null || v.Moduly.Count == 0)
                return l;
            string Z(double x) => Vfp.TransformZ( x, 5 ).Trim();         // TRANSFORM(n, "@Z 99999")
            string Tol(double tp, double tm) => $"+{Vfp.Str( tp )} -{Vfp.Str( tm )}";      // "+"+ALLTRIM(STR(tp))+" -"+ALLTRIM(STR(tm))
            foreach (Modul m in v.Moduly)
            {
                bool nak = m.FNakovek;
                l.Add( new RadekRozmeru
                {
                    FOzn = (m.FOzn ?? "").Trim(),
                    FAt = m.FAk == 0 || nak ? "" : Tol( m.FAtp, m.FAtm ),
                    FBt = m.FBk == 0 || nak ? "" : Tol( m.FBtp, m.FBtm ),
                    FAc = Z( nak ? 0 : m.FAc ),
                    FBc = Z( nak ? 0 : m.FBc ),
                    FLc = Z( nak ? 0 : m.FLc ),
                    FNak = (m.FNak1 ?? "").Trim(),
                    FNakPocet = (Vfp.TransformZ( m.FNak2, 3 ) + (m.FNak3 ?? "")).Trim(),
                    FNakA = Z( nak ? m.FAk : 0 ),
                    FNakB = Z( nak ? m.FBk : 0 ),
                    FNakL = Z( nak ? m.FLk : 0 ),
                    FNakHm = Z( nak ? m.FNakHm : 0 ),
                    FSort = nak ? (int.TryParse( m.FSort, out int s ) ? (s + 400).ToString().PadLeft( 3 ) : m.FSort) : m.FSort      // nakovky az za Da a L
                } );
            }
            var c = v.CelkR;
            if (c.FDk != 0)
                l.Add( new RadekRozmeru { FOzn = "Da", FAt = Tol( c.FDtp, c.FDtm ), FAc = Z( c.FDc ), FSort = "3ZY" } );
            l.Add( new RadekRozmeru { FOzn = v.Moduly[ 0 ].FOsa == "V" ? "L" : "H", FAt = Tol( c.FLtp, c.FLtm ), FLc = Z( c.FLc ), FSort = "3ZZ" } );
            return l.OrderBy( r => r.FSort, StringComparer.Ordinal ).ToList();
        }

        /// <summary> pripravek (VFP TMPHLA FPripravek): typ 60, 61 - dve matrice, 18, 19, 62, 63 - jedna </summary>
        static string Pripravek(RidiciUdaje x)
        {
            string t = (x.FDE01 ?? "").Trim();
            if (t == "60" || t == "61")
                return $"1.Ehv {x.FDA52.TrimEnd()}; 2.Ehv {x.FDA53.TrimEnd()}";
            if (t == "18" || t == "19" || t == "62" || t == "63")
                return $"Ehv {x.FDA52.TrimEnd()}";
            return "";
        }

        /// <summary> material BC (VFP TMPHLA: dm1.fm101 podle d2.f250, stredni material dm1s pres fm107) </summary>
        internal static string Material(string f250)
        {
            f250 = (f250 ?? "").Trim();
            if (f250.Length == 0)
                return "";
            try
            {
                if (!SpravaDat.DataFromSelect( "VYK_TISK_MAT", @"SELECT dm1.fm101, ISNULL(dm1s.fm101, '') AS fsromat FROM dm1
                        LEFT JOIN dm1 AS dm1s ON dm1s.f206 = dm1.fm107 WHERE dm1.f206 = @f250", _addProCmd: false, hide: 1,
                        _parametry: new Dictionary<string, object> { { "f250", f250 } } ))
                    return "";
                DataTable t = Goa.Table( "VYK_TISK_MAT" );
                if (t == null || t.Rows.Count == 0)
                    return "";
                string mat = Convert.ToString( t.Rows[ 0 ][ "fm101" ] ).Trim(), sro = Convert.ToString( t.Rows[ 0 ][ "fsromat" ] ).Trim();
                return sro.Length == 0 ? mat : $"{mat} ({sro})";
            }
            catch
            {
                return "";
            }
        }

        /// <summary> jmeno uzivatele (VFP xV("Users","FName",goa.cUKey)) </summary>
        static string JmenoUzivatele()
        {
            string s = (Goa.UserName ?? "").Trim();
            return s.Length > 0 ? s : (Goa.Ukey ?? "").Trim();
        }

        /// <summary>
        /// vytiskne vykovek (dialog vyberu tiskarny, A4); obraz = nacrt v rozliseni ZvetseniTisku (null = bez nacrtu)
        /// <br>nadpis - VME19 "VÝKOVEK", VME_NACRT (JIS018) "KOVÁŘSKÝ NÁČRT"; texty - misto nacrtu (rucni nacrt, kovana tyc - VFP TmpHla.FText1/2)</br>
        /// <br>nalezato - VFP VME_NACRT 'NZL' sestava REPGNL: na sirku, velky nacrt, zahlavi dole, bez tabulky rozmeru</br>
        /// <br>potrebna - zobrazit potrebnou hmotnost (VFP TMPHLA jen pro nacrt se zabirackami, VME19 vzdy)</br>
        /// </summary>
        public static void Tisk(VykovekUtility.Vykovek v, System.Drawing.Bitmap obraz, string nadpis = "VÝKOVEK", IList<string> texty = null,
                                bool nalezato = false, bool potrebna = true)
        {
            if (v == null)
                return;
            var pd = new PrintDialog();
            pd.PrintTicket.PageOrientation = nalezato ? PageOrientation.Landscape : PageOrientation.Portrait;
            pd.PrintTicket.PageMediaSize = new PageMediaSize( PageMediaSizeName.ISOA4 );
            if (pd.ShowDialog() != true)
                return;
            double sirka = pd.PrintableAreaWidth, vyska = pd.PrintableAreaHeight;
            DrawingVisual dv = nalezato ? StrankaNalezato( v, obraz, sirka, vyska, texty, potrebna ) : Stranka( v, obraz, sirka, vyska, nadpis, texty, potrebna );
            pd.PrintVisual( dv, $"Výkovek {v.Hlavicka.F802} {v.Hlavicka.F213}".Trim() );
        }

        /// <summary>
        /// stranka na sirku (VFP REPGNL - kovarsky technologicky nacrt, velky): nacrt pres celou plochu, pod nim ramecek se zahlavim a paticka
        /// </summary>
        public static DrawingVisual StrankaNalezato(VykovekUtility.Vykovek v, System.Drawing.Bitmap obraz, double sirka, double vyska,
                                                    IList<string> texty = null, bool potrebna = true)
        {
            var h = v.Hlavicka;
            var x = v.Tmx;
            BitmapSource img = obraz == null ? null : NaBitmapSource( obraz );
            string material = Material( h.F250 );

            const double okraj = 30;
            double s = sirka - 2 * okraj;
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                var pero = new Pen( Brushes.Black, 0.8 );

                // --- paticka a zahlavi dole (REPGNL) ---
                FormattedText pata = Text( $"Tisk: {DateTime.Now:d.M.yyyy H:mm}    {JmenoUzivatele()}", 8.5, FontWeights.Normal, Brushes.DimGray );
                double yPata = vyska - okraj - pata.Height;
                dc.DrawText( pata, new Point( okraj, yPata ) );

                const double radek = 19;
                double yz = yPata - 6 - (2 * radek + 8);
                // vraci pravy okraj vypsane hodnoty (relativne k okraji) - dalsi udaj se za ni posune
                double Udaj(double rx, double ry, string popis, string hodnota)
                {
                    FormattedText p = Text( popis, 8.5, FontWeights.Normal, Brushes.DimGray );
                    dc.DrawText( p, new Point( okraj + rx, ry + 2 ) );
                    FormattedText v = Text( hodnota ?? "", 10, FontWeights.SemiBold );
                    dc.DrawText( v, new Point( okraj + rx + p.Width + 4, ry ) );
                    return rx + p.Width + 4 + v.Width;
                }
                double y = yz + 4;
                Udaj( 8, y, "Zakázka:", h.F102 );
                Udaj( s * 0.17, y, "B.č.:", h.F202 );
                double kon = Udaj( s * 0.29, y, "Objednávka:", h.F105 );
                dc.DrawText( Text( h.FNazev, 10, FontWeights.SemiBold ), new Point( okraj + Math.Max( s * 0.52, kon + 12 ), y ) );
                Udaj( s * 0.72, y, "Materiál:", material );
                y += radek;
                Udaj( 8, y, "Výkres:", h.F802 );
                Udaj( s * 0.29, y, "Prov.:", h.F213 );
                Udaj( s * 0.40, y, "Hmotnost [kg]:  kovaná", Cislo( x.F1927 ) );
                if (potrebna)
                    Udaj( s * 0.60, y, "Potřebná:", Cislo( x.F1928 ) );
                Udaj( s * 0.72, y, "Nákovky:", Cislo( x.F1929 ) );
                dc.DrawRoundedRectangle( null, pero, new Rect( okraj, yz, s, 2 * radek + 8 ), 6, 6 );

                // --- nacrt pres zbytek stranky ---
                double yObr = okraj, volnaV = yz - 10 - yObr;
                if (img != null)
                {
                    double obrW = obraz.Width, obrH = obraz.Height;
                    double m = Math.Min( s / obrW, volnaV / obrH );
                    if (m > 0)
                        dc.DrawImage( img, new Rect( okraj + (s - obrW * m) / 2, yObr + (volnaV - obrH * m) / 2, obrW * m, obrH * m ) );
                }
                else if (texty != null && texty.Any( t => !string.IsNullOrWhiteSpace( t ) ))
                {
                    double yt = yObr + volnaV / 3;
                    foreach (string t in texty.Where( t => !string.IsNullOrWhiteSpace( t ) ))
                    {
                        FormattedText ft = Text( t.Trim(), 16, FontWeights.Bold );
                        dc.DrawText( ft, new Point( okraj + (s - ft.Width) / 2, yt ) );
                        yt += ft.Height + 14;
                    }
                }
            }
            return dv;
        }

        /// <summary> stranka tisku (zvlast kvuli testu - ulozeni do PNG) </summary>
        public static DrawingVisual Stranka(VykovekUtility.Vykovek v, System.Drawing.Bitmap obraz, double sirka, double vyska,
                                            string nadpis = "VÝKOVEK", IList<string> texty = null, bool potrebna = true)
        {
            // pomer stran nacrtu podle obrazku (VME19 800 x 500, kovarsky nacrt 800 x 570)
            double obrW = obraz == null ? 800 : obraz.Width, obrH = obraz == null ? 500 : obraz.Height;
            var h = v.Hlavicka;
            var x = v.Tmx;
            BitmapSource img = obraz == null ? null : NaBitmapSource( obraz );
            var rozmery = Rozmery( v );
            string material = Material( h.F250 );

            const double okraj = 38;          // cca 1 cm
            double s = sirka - 2 * okraj;
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                var pero = new Pen( Brushes.Black, 0.8 );
                double y = okraj;

                // --- nadpis ---
                FormattedText ftNadpis = Text( nadpis ?? "", 16, FontWeights.Bold );
                dc.DrawText( ftNadpis, new Point( okraj, y ) );
                y += ftNadpis.Height + 6;

                // --- zahlavi (REPGN: 3 radky udaju) ---
                double yz = y;
                double radek = 19;
                // vraci pravy okraj vypsane hodnoty (relativne k okraji) - dalsi udaj se za ni posune
                double Udaj(double rx, double ry, string popis, string hodnota)
                {
                    FormattedText p = Text( popis, 8.5, FontWeights.Normal, Brushes.DimGray );
                    dc.DrawText( p, new Point( okraj + rx, ry + 2 ) );
                    FormattedText v = Text( hodnota ?? "", 10, FontWeights.SemiBold );
                    dc.DrawText( v, new Point( okraj + rx + p.Width + 4, ry ) );
                    return rx + p.Width + 4 + v.Width;
                }
                y += 4;
                Udaj( 4, y, "Zakázka:", h.F102 );
                Udaj( s * 0.24, y, "B.č.:", h.F202 );
                double kon = Udaj( s * 0.38, y, "Objednávka:", h.F105 );
                dc.DrawText( Text( h.FNazev, 10, FontWeights.SemiBold ), new Point( okraj + Math.Max( s * 0.66, kon + 12 ), y ) );
                y += radek;
                Udaj( 4, y, "Výkres:", h.F802 );
                Udaj( s * 0.38, y, "Prov.:", h.F213 );
                Udaj( s * 0.52, y, "Hmotnost [kg]:  kovaná", Cislo( x.F1927 ) );
                Udaj( s * 0.82, y, "nákovky", Cislo( x.F1929 ) );
                y += radek;
                Udaj( 4, y, "", Pripravek( x ) );
                Udaj( s * 0.24, y, "Materiál:", material );
                if (potrebna)
                    Udaj( s * 0.52, y, "Potřebná:", Cislo( x.F1928 ) );
                y += radek + 4;
                dc.DrawRectangle( null, pero, new Rect( okraj, yz, s, y - yz ) );
                y += 8;

                // --- paticka ---
                FormattedText pata = Text( $"Tisk: {DateTime.Now:d.M.yyyy H:mm}    {JmenoUzivatele()}", 8.5, FontWeights.Normal, Brushes.DimGray );
                double yPata = vyska - okraj - pata.Height;
                dc.DrawText( pata, new Point( okraj, yPata ) );

                // --- tabulka rozmeru (REPGN detail S3) ---
                const double vRadku = 15;
                double vTab = rozmery.Count == 0 ? 0 : 2 * vRadku + 6 + rozmery.Count * vRadku;
                double yTab = yPata - 10 - vTab;

                // --- nacrt (VFP JPG 759 x 524 nad tabulkou) ---
                if (img != null)
                {
                    double volnaV = yTab - 8 - y;
                    double m = Math.Min( s / obrW, volnaV / obrH );
                    if (m > 0)
                    {
                        var rect = new Rect( okraj + (s - obrW * m) / 2, y, obrW * m, obrH * m );
                        dc.DrawImage( img, rect );
                        dc.DrawRectangle( null, new Pen( Brushes.Gray, 0.5 ), rect );
                    }
                }
                else if (texty != null && texty.Any( t => !string.IsNullOrWhiteSpace( t ) ))
                {
                    // rucni nacrt / kovana tyc: texty uprostred plochy nacrtu (VFP lblTyc1 / lblTyc2)
                    double yt = y + Math.Max( 20, (yTab - y) / 3 );
                    foreach (string t in texty.Where( t => !string.IsNullOrWhiteSpace( t ) ))
                    {
                        FormattedText ft = Text( t.Trim(), 14, FontWeights.Bold );
                        dc.DrawText( ft, new Point( okraj + (s - ft.Width) / 2, yt ) );
                        yt += ft.Height + 12;
                    }
                }

                if (rozmery.Count > 0)
                {
                    // sloupce v pomeru REPGN (sirka 800): ozn, tol A, tol B, A, B, L | nakovek, pocet, A, B, L, hmotnost
                    double[] xs = { 20, 62, 121, 199, 253, 305, 354, 501, 605, 649, 689, 734, 792 };
                    double k = s / 800.0;
                    double X(int i) => okraj + xs[ i ] * k;
                    double yy = yTab;
                    dc.DrawText( Text( "Tolerance", 9, FontWeights.SemiBold ), new Point( X( 1 ), yy ) );
                    dc.DrawText( Text( "Výkresové rozměry", 9, FontWeights.SemiBold ), new Point( X( 3 ), yy ) );
                    dc.DrawText( Text( "Nákovky", 9, FontWeights.SemiBold ), new Point( X( 6 ), yy ) );
                    FormattedText ptz = Text( $"PTZ: {x.F1826}", 9, FontWeights.SemiBold );
                    dc.DrawText( ptz, new Point( okraj + s - ptz.Width, yy ) );
                    yy += vRadku;
                    string[] hl = { "", "D/A", "B/d", "D/A", "B/d", "L/H", "Nákovek", "Počet", "D/A", "B", "L", "Hmotnost" };
                    for (int i = 1; i < hl.Length; i++)
                        dc.DrawText( Text( hl[ i ], 8.5, FontWeights.Normal, Brushes.DimGray ), new Point( X( i ), yy ) );
                    yy += vRadku + 2;
                    dc.DrawLine( pero, new Point( okraj, yy - 2 ), new Point( okraj + s, yy - 2 ) );
                    foreach (RadekRozmeru r in rozmery)
                    {
                        string[] hod = { r.FOzn, r.FAt, r.FBt, r.FAc, r.FBc, r.FLc, r.FNak, r.FNakPocet, r.FNakA, r.FNakB, r.FNakL, r.FNakHm };
                        for (int i = 0; i < hod.Length; i++)
                            if ((hod[ i ] ?? "").Length > 0)
                                dc.DrawText( Text( hod[ i ], 9, i == 0 ? FontWeights.SemiBold : FontWeights.Normal ), new Point( X( i ), yy ) );
                        yy += vRadku;
                    }
                }
            }
            return dv;
        }

        static string Cislo(double x) => Vfp.Str( x );

        static FormattedText Text(string text, double velikost, FontWeight tloustka, Brush barva = null)
            => new FormattedText( text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                                  new Typeface( new FontFamily( "Segoe UI" ), FontStyles.Normal, tloustka, FontStretches.Normal ),
                                  velikost * 96.0 / 72.0, barva ?? Brushes.Black, 1.0 );

        [DllImport( "gdi32.dll" )]
        static extern bool DeleteObject(IntPtr hObject);

        /// <summary> GDI+ obrazek -> WPF BitmapSource (zmrazeny) </summary>
        static BitmapSource NaBitmapSource(System.Drawing.Bitmap bmp)
        {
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
