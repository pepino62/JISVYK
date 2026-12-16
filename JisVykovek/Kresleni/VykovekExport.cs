// Export nacrtu vykovku do hrubovaciho nacrtu (VFP VME19_EXPORT + _XGNH '04' -> frmGN TmgImport).
//   VFP: kopie Tmg, zvetseni (InputBox 1.4, max 1.6), zarovnani na rastr 20 bodu editoru (hrubovna pouziva rastr 2),
//        sipky kot (FCara 'S') maji vyjimku - spicka na rastr, druhy konec 10 / 2 body od spicky;
//        soubor DBF -> frmGN novy nacrt (F9401 prazdny), druh 04, objekt F224.
//   VFP skript mel v poslednim radku chybnou uvozovku a export nikdy nefungoval; zvetsoval jen typy 2, 5, 9.
//   C#: vsechny typy prvku se prevedou do jednotek JISNACRT (databaze 640 x 400 = editor / 2), pocita se s posunem
//       nacrtu jako na obrazovce; srafovana elipticka vysec (typ 8 vypoctoveho nacrtu) -> kruhova vysec grafickeho nacrtu.
//   predani: JSON seznam prvku (nazvy vlastnosti jako JISNACRT NacrtPrvek) v Goa.PathTmp, parametr IMPORT.
using JISVYK.VykovekUtility;
using JisResources;
using JisResources.Sources;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace JISVYK.Kresleni
{
    public static class VykovekExport
    {
        /// <summary> VFP cZoom = "1.4" </summary>
        public const double ZvetseniVychozi = 1.4;
        /// <summary> VFP IF nZoom &lt;= 0 OR nZoom &gt; 1.6 -&gt; 1.4 (plocha 800 x 500 x 1.6 = editor 1280 x 800) </summary>
        public const double ZvetseniMax = 1.6;
        /// <summary> rastr v bodech editoru frmGN (VFP 20*ROUND(x/20,0)) </summary>
        const double Rastr = 20;
        /// <summary> meritko editoru frmGN (body editoru = jednotky databaze x 2) </summary>
        const double MeritkoEditoru = 2;

        /// <summary> prvek pro JISNACRT (vlastnosti shodne s JISNACRT.NacrtUtility.NacrtPrvek) </summary>
        public class PrvekNacrtu
        {
            public string Poradi { get; set; } = "";
            public string Typ { get; set; } = "";
            public double X1 { get; set; }
            public double Y1 { get; set; }
            public double X2 { get; set; }
            public double Y2 { get; set; }
            public double X3 { get; set; }
            public double Y3 { get; set; }
            public string Cara { get; set; } = "";
            public string Text { get; set; } = "";
            /// <summary> VFP RGB() = R + 256*G + 65536*B </summary>
            public int Barva { get; set; }
        }

        /// <summary> VFP nZoom: neplatne nebo prilis velke zvetseni = 1.4 </summary>
        public static double PlatneZvetseni(double zvetseni) => zvetseni <= 0 || zvetseni > ZvetseniMax ? ZvetseniVychozi : zvetseni;

        /// <summary>
        /// prevod prvku vypoctoveho nacrtu (souradnice obrazovky 800 x 500 bez posunu) na prvky grafickeho nacrtu
        /// </summary>
        /// <param name="rastr"> zarovnat na rastr 20 bodu editoru (VFP vzdy); bez rastru presne rozmery </param>
        public static List<PrvekNacrtu> Prevod(IEnumerable<Prvek> prvky, double posunX, double posunY, double zvetseni, bool rastr = true)
        {
            zvetseni = PlatneZvetseni( zvetseni );
            var vysledek = new List<PrvekNacrtu>();
            // body editoru (osa Y nahoru jako v obou nacrtech)
            double EX(double x) => (x + posunX) * zvetseni;
            double EY(double y) => (y + posunY) * zvetseni;
            double Delka(double d) => d * zvetseni / MeritkoEditoru;
            double Db(double e) => e / MeritkoEditoru;
            double R(double e) => rastr ? Rastr * Vfp.Round( e / Rastr, 0 ) : e;

            int n = 0;
            foreach (Prvek p in prvky)
            {
                var q = new PrvekNacrtu { Typ = p.Typ, Cara = p.Cara ?? "", Text = (p.Text ?? "").TrimEnd(), Barva = Rgb( p ) };
                switch (p.Typ)
                {
                    case "2":       // usecka; F3Y sila (vypoctovy nacrt ji ma v F3X, kresleni ji nepouziva)
                        {
                            double x1 = EX( p.X1 ), y1 = EY( p.Y1 ), x2 = EX( p.X2 ), y2 = EY( p.Y2 );
                            if (q.Cara == "S" && rastr)
                            {
                                // sipka koty (VFP vyjimka): spicka na rastr, druhy konec podle smeru sipky
                                double sx = R( x1 ), sy = R( y1 ), nx = x2 - x1, ny = y2 - y1;
                                if (Math.Abs( nx ) > Math.Abs( ny ) && ny != 0 && nx != 0)
                                {
                                    x2 = sx + (nx > 0 ? 10 : -10);
                                    y2 = sy + (ny > 0 ? 2 : -2);
                                }
                                else if (Math.Abs( nx ) < Math.Abs( ny ) && ny != 0 && nx != 0)
                                {
                                    x2 = sx + (nx > 0 ? 2 : -2);
                                    y2 = sy + (ny > 0 ? 10 : -10);
                                }
                                // jine smery VFP nemenil (druhy konec zustane jen zvetseny)
                                x1 = sx;
                                y1 = sy;
                            }
                            else
                            {
                                x1 = R( x1 ); y1 = R( y1 ); x2 = R( x2 ); y2 = R( y2 );
                            }
                            q.X1 = Db( x1 ); q.Y1 = Db( y1 ); q.X2 = Db( x2 ); q.Y2 = Db( y2 );
                            q.Y3 = p.X3;
                            break;
                        }

                    case "5":       // text - poloha na rastr, smer (F2X) beze zmeny, mensi pismo (pozadavek uzivatele 2026-12-15)
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = p.X2;
                        q.Cara = MensiPismo( q.Cara );
                        break;

                    case "3":       // kruznice - stred na rastr, polomer zvetsit
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = Delka( p.X2 );
                        q.X3 = 360;
                        q.Y3 = p.Y3;
                        break;

                    case "4":       // kruhovy oblouk - stred na rastr, polomer zvetsit, uhly beze zmeny
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = Delka( p.X2 );
                        q.Y2 = p.Y2;
                        q.X3 = p.X3;
                        q.Y3 = p.Y3;
                        break;

                    case "7":       // elipticky oblouk - stred na rastr, osy zvetsit, uhly beze zmeny
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = Delka( p.X2 );
                        q.Y2 = Delka( p.Y2 );
                        q.X3 = p.X3;
                        q.Y3 = p.Y3;
                        break;

                    case "8":
                        {
                            // vypoctovy nacrt: elipticka vysec (sirka, vyska, uhel od, uhel vysece v GDI - osa Y dolu)
                            // graficky nacrt: kruhova vysec (polomer, uhel od, uhel do - matematicky smer)
                            double start = p.X3, rozsah = p.Y3;
                            double a = rozsah >= 0 ? 360 - start - rozsah : 360 - start;
                            double b = rozsah >= 0 ? 360 - start : 360 - start - rozsah;
                            q.X1 = Db( R( EX( p.X1 ) ) );
                            q.Y1 = Db( R( EY( p.Y1 ) ) );
                            q.X2 = Delka( (p.X2 + p.Y2) / 4.0 );
                            q.Y2 = Uhel( a );
                            q.X3 = Uhel( b );
                            break;
                        }

                    case "9":       // srafy v obdelniku - rohy na rastr
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = Db( R( EX( p.X2 ) ) );
                        q.Y2 = Db( R( EY( p.Y2 ) ) );
                        break;

                    case "A":       // srafy / bila vypln v trojuhelniku - vrcholy na rastr
                    case "B":
                        q.X1 = Db( R( EX( p.X1 ) ) );
                        q.Y1 = Db( R( EY( p.Y1 ) ) );
                        q.X2 = Db( R( EX( p.X2 ) ) );
                        q.Y2 = Db( R( EY( p.Y2 ) ) );
                        q.X3 = Db( R( EX( p.X3 ) ) );
                        q.Y3 = Db( R( EY( p.Y3 ) ) );
                        break;

                    default:        // obrazky (6, C) vypoctovy nacrt nevytvari
                        continue;
                }
                q.Poradi = (++n).ToString( "000" );
                vysledek.Add( q );
            }
            return vysledek;
        }

        /// <summary>
        /// velikost pisma v grafickem nacrtu o dva stupne mensi: 4 (12 b) -&gt; 2 (9 b), 3 (10 b) -&gt; 1 (7 b);
        /// editor zvetsuje i pismo, texty vypoctoveho nacrtu by byly proti zvetsene geometrii prilis velke
        /// </summary>
        static string MensiPismo(string cara)
        {
            switch (cara)
            {
                case "4": return "2";
                case "3": return "1";
                default: return cara;
            }
        }

        /// <summary> uhel do intervalu 0 - 360 </summary>
        static double Uhel(double u)
        {
            u %= 360;
            return u < 0 ? u + 360 : u;
        }

        /// <summary> barva prvku jako VFP RGB(): FWColor, jinak FColor 0 cerna, 1 cervena, 2 modra, 3 zelena, 4 fialova, jinak seda (jako VykovekKresleni) </summary>
        static int Rgb(Prvek p)
        {
            if (p.WBarva != 0)
                return p.WBarva;
            System.Drawing.Color c;
            switch (p.Barva)
            {
                case 0: return 0;
                case 1: c = System.Drawing.Color.Red; break;
                case 2: c = System.Drawing.Color.Blue; break;
                case 3: c = System.Drawing.Color.Green; break;
                case 4: c = System.Drawing.Color.Violet; break;
                default: c = System.Drawing.Color.Gray; break;
            }
            return c.R + 256 * c.G + 65536 * c.B;
        }

        /// <summary>
        /// ulozi prvky do docasneho souboru pro JISNACRT (JISNACRT soubor po nacteni smaze);
        /// vraci jen jmeno souboru v Goa.PathTmp - parametr IMPORT jde pres tabulku ParamKey (fcval char(50), cela cesta se nevejde)
        /// </summary>
        public static string UlozSoubor(List<PrvekNacrtu> prvky)
        {
            string slozka = string.IsNullOrWhiteSpace( Goa.PathTmp ) ? Path.GetTempPath() : Goa.PathTmp;
            Directory.CreateDirectory( slozka );
            string jmeno = $"JISVYK_HRUB_{Guid.NewGuid().ToString( "N" ).Substring( 0, 12 )}.json";
            File.WriteAllText( Path.Combine( slozka, jmeno ), JsonConvert.SerializeObject( prvky, Formatting.Indented ), new System.Text.UTF8Encoding( false ) );
            return jmeno;
        }
    }
}
