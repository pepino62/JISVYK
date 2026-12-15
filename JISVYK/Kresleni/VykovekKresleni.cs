using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace JISVYK.Kresleni
{
    /// <summary>
    /// vykresleni nacrtu vykovku do bitmapy pres GDI+ (System.Drawing) - VFP libgdi NCanvas.BeforeDraw
    /// <br>souradnice prvku jsou pixely (osa Y nahoru): X = x + PosunX, Y = Vyska - y - PosunY (VFP TrX / TrY)</br>
    /// <br>VME19: obrazek NCanvas 800 x 500 (cntCanvasV 802 x 502 bez okraju); vypocet nacrtu pocita s plochou 800 x 540</br>
    /// </summary>
    public class VykovekKresleni
    {
        /// <summary> sirka obrazku v pixelech (VFP NCanvas.Width) </summary>
        public int Sirka { get; set; } = 800;
        /// <summary> vyska obrazku v pixelech (VFP NCanvas.Height - pouziva TrY) </summary>
        public int Vyska { get; set; } = 500;
        /// <summary> pismo textu (VFP NCanvas.cFont - ZDAS "JIS-Lucida Console") </summary>
        public string Pismo { get; set; } = "JIS-Lucida Console";
        /// <summary> slozka obrazku prvku typu C / 6 (VFP goa.cPath + "\BMP\") </summary>
        public string CestaObrazku { get; set; } = "";

        /// <summary> chybejici soubory obrazku pri poslednim kresleni (VFP xErr "Nenalezena externí součást náčrtu") </summary>
        public List<string> ChybejiciObrazky { get; } = new List<string>();

        double posunX, posunY;

        /// <summary>
        /// VFP NCanvas.Draw -> BeforeDraw: nejdriv stav nacrtu (PredKreslenim - ModulMinL, PosunY), pak prvky do nove bitmapy
        /// <br>zvetseni &gt; 1 = vyssi rozliseni (rozvrzeni stejne jako v plose Sirka x Vyska)</br>
        /// </summary>
        public Bitmap Vykresli(VykovekNacrt nacrt, IList<Prvek> prvky, double zvetseni = 1.0)
        {
            nacrt.PredKreslenim( prvky );
            return Vykresli( prvky, nacrt.PosunX, VejdeSe( prvky, nacrt.PosunY ), zvetseni );
        }

        /// <summary> posun nacrtu jako pri kresleni na obrazovku (export do hrubovaciho nacrtu) </summary>
        public (double x, double y) Posun(VykovekNacrt nacrt, IList<Prvek> prvky)
        {
            nacrt.PredKreslenim( prvky );
            return (nacrt.PosunX, VejdeSe( prvky, nacrt.PosunY ));
        }

        /// <summary>
        /// oprava proti VFP: posun Y pocita s plochou 540 bodu, obrazek ma ale vysku 500 - horni kota svisleho vykovku
        /// (napr. prumer nad modulem D1) se usekla. Pokud nacrt presahuje horni okraj, posune se dolu, pokud se tim
        /// neusekne spodek (jinak se nacrt vystredi).
        /// </summary>
        double VejdeSe(IList<Prvek> prvky, double posunY)
        {
            if (prvky == null || prvky.Count == 0)
                return posunY;
            const int okraj = 4;
            double horni = double.MinValue, dolni = double.MaxValue;
            {
                foreach (Prvek p in prvky)
                {
                    double h, d;
                    switch (p.Typ)
                    {
                        case "2":
                            h = Math.Max( p.Y1, p.Y2 );
                            d = Math.Min( p.Y1, p.Y2 );
                            break;
                        case "5":
                            using (Font pf = NovePismo( VelikostPisma( p.Cara, p.X2 == 17 ) ))
                            {
                                string text = (p.Text ?? "").TrimEnd();
                                h = p.Y1 + (p.X2 == 1 || p.X2 == 17 ? MetrikaPisma.Delka( text, pf ) : MetrikaPisma.Vyska( pf ));
                                d = p.Y1;
                            }
                            break;
                        default:
                            continue;
                    }
                    horni = Math.Max( horni, h );
                    dolni = Math.Min( dolni, d );
                }
            }
            if (horni == double.MinValue)
                return posunY;
            // obrazovka: y = Vyska - Y - posunY
            double maxPosun = Vyska - okraj - horni;     // horni okraj nacrtu viditelny
            double minPosun = okraj - dolni;              // dolni okraj nacrtu viditelny
            if (posunY <= maxPosun)
                return posunY;
            return maxPosun >= minPosun ? maxPosun : (maxPosun + minPosun) / 2;
        }

        /// <summary> prvky do nove bitmapy s danym posunem (VFP nPosunX / nPosunY) </summary>
        public Bitmap Vykresli(IList<Prvek> prvky, double posunX, double posunY, double zvetseni = 1.0)
        {
            if (zvetseni <= 0)
                zvetseni = 1.0;
            int w = Math.Max( 1, (int)Math.Ceiling( Sirka * zvetseni ) );
            int h = Math.Max( 1, (int)Math.Ceiling( Vyska * zvetseni ) );
            var bmp = new Bitmap( w, h, PixelFormat.Format24bppRgb );
            bmp.SetResolution( 96, 96 );        // body pisma (GraphicsUnit.Point) jako na obrazovce VFP
            using (Graphics g = Graphics.FromImage( bmp ))
            {
                g.ScaleTransform( (float)zvetseni, (float)zvetseni );
                Kresli( g, prvky, posunX, posunY );
            }
            return bmp;
        }

        /// <summary> VFP NCanvas.BeforeDraw - kresleni prvku v poradi vlozeni </summary>
        public void Kresli(Graphics g, IList<Prvek> prvky, double posunX, double posunY)
        {
            this.posunX = posunX;
            this.posunY = posunY;
            ChybejiciObrazky.Clear();
            g.Clear( Color.White );                       // VFP This.Clear(0xffffff)
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (prvky == null)
                return;
            foreach (Prvek p in prvky)
            {
                try
                {
                    KresliPrvek( g, p );
                }
                catch (Exception ex)
                {
                    // chybny prvek nesmi zastavit kresleni ostatnich (napr. nulovy rozmer oblouku)
                    System.Diagnostics.Debug.WriteLine( $"VykovekKresleni {p}: {ex.Message}" );
                }
            }
        }

        #region <<< Transformace souradnic (VFP NCanvas.TrX / TrY / Angle / Sweep) >>>

        float X(double x) => (float)(x + posunX);
        float Y(double y) => (float)(Vyska - y - posunY);

        /// <summary> VFP Angle / xGN_Angle: uhel na souradny system GDI (osa Y dolu) </summary>
        static float Uhel(double uhel)
        {
            double a = 360 - uhel;
            if (a >= 360) a -= 360;
            if (a <= -360) a += 360;
            return (float)a;
        }

        /// <summary> VFP Sweep / xGN_Sweep: uhlova vzdalenost v souradnem systemu GDI </summary>
        static float Rozsah(double start, double konec)
        {
            double s = -(360 - start + konec);
            if (s > 360) s -= 360;
            if (s < -360) s += 360;
            return (float)s;
        }

        #endregion

        #region <<< Barvy, pera, stetce, pismo >>>

        /// <summary> VFP RGB() cislo -> barva (R + 256*G + 65536*B) </summary>
        public static Color ZVfpRgb(int rgb) => Color.FromArgb( rgb & 0xFF, (rgb >> 8) & 0xFF, (rgb >> 16) & 0xFF );

        /// <summary> barva prvku: FWColor, jinak FColor 0 Black, 1 Red, 2 Blue, 3 Green, 4 Violet, jinak Gray (GDI+ pojmenovane barvy) </summary>
        static Color Barva(Prvek p)
        {
            if (p.WBarva != 0)
                return ZVfpRgb( p.WBarva );
            switch (p.Barva)
            {
                case 0: return Color.Black;
                case 1: return Color.Red;
                case 2: return Color.Blue;
                case 3: return Color.Green;
                case 4: return Color.Violet;
                default: return Color.Gray;
            }
        }

        /// <summary>
        /// VFP NCanvas.SetPen: sila a styl podle druhu cary
        /// <br>sila ulozena v F3X se nepouzije - Usecka vola SetPen vzdy se 3 parametry, prepis sily je jen pri PCOUNT() == 2</br>
        /// </summary>
        static Pen Pero(string cara, Color barva)
        {
            float sila;
            DashStyle styl = DashStyle.Solid;
            switch (cara)
            {
                case "1": sila = 3f; break;                                // silna
                case "2": sila = 1f; break;                                // tenka
                case "3": sila = 1.3f; styl = DashStyle.DashDot; break;    // cerchovana (1 - tecky splyvaly s carkami)
                case "4": sila = 1.3f; styl = DashStyle.Dash; break;       // carkovana
                case "S": sila = 2f; break;                                // stredni - sipky kot
                default: sila = 1f; break;
            }
            return new Pen( barva, sila ) { DashStyle = styl };
        }

        /// <summary> VFP HatchBrush.New(VAL(srafy), barva, bila); "Z" = vymazat (bila) </summary>
        static Brush Srafy(string styl, Color barva)
        {
            if (styl == "Z")
                return new SolidBrush( Color.White );
            int.TryParse( (styl ?? "").Trim(), out int n );     // VFP VAL() - neciselne = 0
            // pozor: HatchStyle.Max = 4 (LargeGrid) - historicka hodnota, skutecny rozsah je 0..52 (SolidDiamond); 5 = DiagonalCross (nakovky)
            if (n < (int)HatchStyle.Horizontal || n > (int)HatchStyle.SolidDiamond)
                n = 0;
            return new HatchBrush( (HatchStyle)n, barva, Color.White );
        }

        /// <summary> tucne pismo v bodech; neni-li nainstalovano, Lucida Console </summary>
        internal static Font NovePismo(string pismo, float velikost)
        {
            try
            {
                var f = new Font( pismo, velikost, FontStyle.Bold, GraphicsUnit.Point );
                if (!string.Equals( f.Name, pismo, StringComparison.OrdinalIgnoreCase ))
                {
                    f.Dispose();
                    return new Font( "Lucida Console", velikost, FontStyle.Bold, GraphicsUnit.Point );
                }
                return f;
            }
            catch (ArgumentException)
            {
                return new Font( "Lucida Console", velikost, FontStyle.Bold, GraphicsUnit.Point );
            }
        }

        #endregion

        #region <<< Prvky (VFP NCanvas.BeforeDraw) >>>

        void KresliPrvek(Graphics g, Prvek p)
        {
            switch (p.Typ)
            {
                case "2":   // usecka (VFP Usecka)
                    using (Pen pero = Pero( p.Cara, Barva( p ) ))
                        g.DrawLine( pero, X( p.X1 ), Y( p.Y1 ), X( p.X2 ), Y( p.Y2 ) );
                    break;

                case "3":   // kruznice (VFP Kruznice)
                    {
                        float r = p.X2;
                        if (r > 0)
                            using (Pen pero = Pero( p.Cara, Barva( p ) ))
                                g.DrawArc( pero, X( p.X1 ) - r, Y( p.Y1 ) - r, 2 * r, 2 * r, 0, 360 );
                        break;
                    }

                case "4":   // kruhovy oblouk (VFP Oblouk) - stejny pocatecni a koncovy uhel se nekresli (byla by kruznice)
                    {
                        float r = p.X2;
                        if (p.Y2 != p.X3 && r > 0)
                            using (Pen pero = Pero( p.Cara, Barva( p ) ))
                                g.DrawArc( pero, X( p.X1 ) - r, Y( p.Y1 ) - r, 2 * r, 2 * r, Uhel( p.Y2 ), Rozsah( p.Y2, p.X3 ) );
                        break;
                    }

                case "5":   // text
                    if (p.X2 == 17)
                        TextStarySvisly( g, p );    // 'stary' svisly text (VFP Text)
                    else if (p.X2 == 1)
                        TextSvisly( g, p );         // 'novy' svisly text (VFP TextS)
                    else
                        TextVodorovny( g, p );      // VFP TextV
                    break;

                case "6":   // 'stara' bitmapa - prevadi se do negativu
                    Obrazek( g, p, negativ: true );
                    break;

                case "7":   // elipticky oblouk (VFP EOblouk) - stred, sirka, vyska, uhel od, uhel oblouku
                    {
                        float w = p.X2, h = p.Y2;
                        if (w > 0 && h > 0)
                            using (Pen pero = Pero( p.Cara, Barva( p ) ))
                                g.DrawArc( pero, X( p.X1 ) - w / 2, Y( p.Y1 ) - h / 2, w, h, p.X3, p.Y3 );
                        break;
                    }

                case "8":   // srafy v elipticke vyseci - vzdy cerne
                    if (p.Zdroj == "G")
                    {
                        // VFP esrafy2 (graficky nacrt): X bez TrX, uhly start / konec
                        float r = p.X2;
                        if (r > 0)
                            using (Brush b = Srafy( p.Cara, Color.Black ))
                                g.FillPie( b, p.X1 - r, Y( p.Y1 ) - r, 2 * r, 2 * r, Uhel( p.Y2 ), Rozsah( p.Y2, p.X3 ) );
                    }
                    else
                    {
                        // VFP ESrafy (vypoctovy nacrt): uhel od a uhel vysece se pouziji primo
                        float w = p.X2, h = p.Y2;
                        if (w > 0 && h > 0)
                            using (Brush b = Srafy( p.Cara, Color.Black ))
                                g.FillPie( b, X( p.X1 ) - w / 2, Y( p.Y1 ) - h / 2, w, h, p.X3, p.Y3 );
                    }
                    break;

                case "9":   // srafy v obdelniku (VFP Srafy) - FWColor, jinak cerne
                    {
                        float w = p.X2 - p.X1, h = p.Y2 - p.Y1;
                        if (w > 0 && h > 0)
                            using (Brush b = Srafy( p.Cara, p.WBarva != 0 ? ZVfpRgb( p.WBarva ) : Color.Black ))
                                g.FillRectangle( b, X( p.X1 ), Y( p.Y2 ), w, h );
                        break;
                    }

                case "A":   // srafy v trojuhelniku (VFP Srafy3) - vzdy cerne
                    using (Brush b = Srafy( p.Cara, Color.Black ))
                        g.FillPolygon( b, Trojuhelnik( p ) );
                    break;

                case "B":   // vyplneny trojuhelnik - bily (VFP Vypln3)
                    using (Brush b = new SolidBrush( Color.White ))
                        g.FillPolygon( b, Trojuhelnik( p ) );
                    break;

                case "C":   // 'nova' bitmapa
                    Obrazek( g, p, negativ: false );
                    break;
            }
        }

        PointF[] Trojuhelnik(Prvek p)
            => new[] { new PointF( X( p.X1 ), Y( p.Y1 ) ), new PointF( X( p.X2 ), Y( p.Y2 ) ), new PointF( X( p.X3 ), Y( p.Y3 ) ) };

        #endregion

        #region <<< Obrazky (VFP NCanvas.Bmp) >>>

        static readonly ColorMatrix maticeNegativ = new ColorMatrix( new[]
        {
            new float[] { -1, 0, 0, 0, 0 },
            new float[] { 0, -1, 0, 0, 0 },
            new float[] { 0, 0, -1, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 },
            new float[] { 1, 1, 1, 0, 1 }
        } );

        /// <summary>
        /// obrazek ze souboru (FText) ve slozce CestaObrazku - generator vykovku je nevytvari
        /// <br>novy (C): levy horni roh F1 bez transformace, velikost F2 - F1 se zachovanim pomeru stran; stary (6): plocha 800 x 600, negativ</br>
        /// </summary>
        void Obrazek(Graphics g, Prvek p, bool negativ)
        {
            string nazev = (p.Text ?? "").Trim();
            string soubor = Path.Combine( CestaObrazku ?? "", nazev );
            if (nazev.Length == 0 || !File.Exists( soubor ))
            {
                ChybejiciObrazky.Add( soubor );
                return;
            }
            using (Image img = NactiObrazek( soubor ))
            {
                if (negativ)
                {
                    using (var attr = new ImageAttributes())
                    {
                        attr.SetColorMatrix( maticeNegativ );
                        g.DrawImage( img, new Rectangle( 0, 0, 800, 600 ), 0, 0, 640, 480, GraphicsUnit.Pixel, attr );
                    }
                    return;
                }
                float sirka = p.X2 - p.X1, vyska = p.Y2 - p.Y1;
                if (sirka <= 0 || vyska <= 0)
                    return;
                float kw = img.Width / sirka, kh = img.Height / vyska;
                if (kw > kh)
                    vyska = img.Height / kw;     // rozhoduje sirka
                else
                    sirka = img.Width / kh;      // rozhoduje vyska
                g.DrawImage( img, p.X1, p.Y1, sirka, vyska );     // VFP nPosunBmp = 0
            }
        }

        /// <summary> obrazek bez zamceni souboru </summary>
        static Image NactiObrazek(string soubor)
        {
            byte[] data = File.ReadAllBytes( soubor );
            using (var ms = new MemoryStream( data ))
            using (Image tmp = Image.FromStream( ms ))
                return new Bitmap( tmp );
        }

        #endregion

        #region <<< Texty (VFP NCanvas.TextV / TextS / Text) >>>

        /// <summary>
        /// VFP: v textu ` = prumer, @ = plus-minus, ~ = stupne
        /// <br>(VFP menil bajty UTF-16 retezce - tim kazil i znaky s nizsim bajtem 0x60 / 0x40 / 0x7E; zde se meni jen tyto tri znaky)</br>
        /// </summary>
        public static string ZnakyTextu(string text)
            => (text ?? "").Replace( '`', 'ø' ).Replace( '@', '±' ).Replace( '~', '°' );

        /// <summary> velikost pisma podle FCara (VFP ZDAS bez role 001); staryText = VFP Text (nema vetev "0") </summary>
        static float VelikostPisma(string velikost, bool staryText)
        {
            switch (velikost)
            {
                case "0": return staryText ? 14f : 5f;
                case "1": return 7f;
                case "2": return 9f;
                case "3": return 10f;
                case "4": return 12f;
                case "9": return 32f;
                default: return 14f;
            }
        }

        Font NovePismo(float velikost) => NovePismo( Pismo, velikost );

        static Brush StetecTextu(Prvek p) => new SolidBrush( Barva( p ) );

        /// <summary> VFP NCanvas.TextV - vodorovny text, F1 = levy dolni roh </summary>
        void TextVodorovny(Graphics g, Prvek p)
        {
            string text = (p.Text ?? "").TrimEnd();
            float posunXT = 0, posunYT = 0;     // VFP nShiftX / nShiftY
            switch (p.Cara)
            {
                case "0": posunXT = 5; break;
                case "3": posunYT = 3; posunXT = -3; break;
                case "4": posunXT = -4; break;
            }
            using (Font f = NovePismo( VelikostPisma( p.Cara, false ) ))
            using (Brush b = StetecTextu( p ))
            using (var sf = new StringFormat())
            {
                int vyska = MetrikaPisma.Vyska( f ), vyskaNad = MetrikaPisma.Vyska( f, true ), delka = MetrikaPisma.Delka( text, f );
                float x = X( p.X1 ) + posunXT, y = Y( p.Y1 );
                g.FillRectangle( Brushes.White, x, y - vyskaNad + posunYT, delka, Math.Max( 0, vyskaNad - 3 ) );   // vycisteni podkladu
                g.DrawString( ZnakyTextu( text ), f, b, new RectangleF( x, y - vyska + posunYT, 2 * delka, vyska ), sf );
            }
        }

        /// <summary> VFP NCanvas.TextS - 'novy' svisly text, otoceni o -90 stupnu kolem F1 </summary>
        void TextSvisly(Graphics g, Prvek p)
        {
            string text = (p.Text ?? "").TrimEnd();
            using (Font f = NovePismo( VelikostPisma( p.Cara, false ) ))
            using (Brush b = StetecTextu( p ))
            using (var sf = new StringFormat())
            {
                int vyska = MetrikaPisma.Vyska( f ), vyskaNad = MetrikaPisma.Vyska( f, true ), delka = MetrikaPisma.Delka( text, f );
                float x = X( p.X1 ), y = Y( p.Y1 );
                GraphicsState stav = g.Save();
                try
                {
                    g.TranslateTransform( x, y );
                    g.RotateTransform( -90 );
                    g.TranslateTransform( -x, -y );
                    g.FillRectangle( Brushes.White, x, y - vyska, delka, vyskaNad );
                    g.DrawString( ZnakyTextu( text ), f, b, new RectangleF( x, y - vyska, 2 * delka, vyska ), sf );
                }
                finally
                {
                    g.Restore( stav );
                }
            }
        }

        /// <summary> VFP NCanvas.Text (pnMode 17) - 'stary' svisly text (generator: svisle koty, ciste rozmery) </summary>
        void TextStarySvisly(Graphics g, Prvek p)
        {
            string text = (p.Text ?? "").TrimEnd();
            float posunXS = p.Cara == "4" ? -6 : 0;                                              // VFP nShiftXS
            int sirkaZnaku = (p.Cara == "1" || p.Cara == "2") ? 7 : p.Cara == "9" ? 10 : 8;     // VFP nSirFS
            using (Font f = NovePismo( VelikostPisma( p.Cara, true ) ))
            using (Brush b = StetecTextu( p ))
            using (var sf = new StringFormat())
            {
                int vyska = MetrikaPisma.Vyska( f ), delka = MetrikaPisma.Delka( text, f );
                float x = X( p.X1 ), y = Y( p.Y1 ) + text.Length * sirkaZnaku;
                GraphicsState stav = g.Save();
                try
                {
                    g.TranslateTransform( x, y );
                    g.RotateTransform( -90 );
                    g.TranslateTransform( -x, -y );
                    g.FillRectangle( Brushes.White, x + posunXS, y, delka, vyska * 0.8f );
                    g.DrawString( ZnakyTextu( text ), f, b, new RectangleF( x + posunXS, y, 2 * delka, vyska ), sf );
                }
                finally
                {
                    g.Restore( stav );
                }
            }
        }

        #endregion
    }
}
