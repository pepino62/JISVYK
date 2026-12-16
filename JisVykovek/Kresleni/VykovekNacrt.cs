using JISVYK.VykovekUtility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace JISVYK.Kresleni
{
    /// <summary>
    /// vypoctovy nacrt vykovku - prevod modulu (VFP cursor Moduly) a celkovych rozmeru (cursor CelkR) na graficke prvky (cursor Tmg)
    /// <br>= VFP libgdi NCanvas.DataPrepV a vse, co vola (Uprava, Prepocet, Prumer, Kvadrat, Kuzel, Kotouc, Krouzek, Pouzdro, KPouzdro, koty ...)</br>
    /// <br>jen vetev ZDAS (goa.cProject $ "VITKOVICE" = .F.), cTyp = "V"</br>
    /// <br>objekt drzi stav mezi volanimi jako VFP objekt NCanvas (napr. ModulMinL, KotoucKoef, smer sraf, PosunY) - pro jeden formular pouzivat jednu instanci</br>
    /// <br>poradi volani jako VFP cntCanvasV.Refresh: Vytvor (DataPrepV) -> VykovekKresleni.Vykresli (Draw -> BeforeDraw, vola PredKreslenim)</br>
    /// </summary>
    public class VykovekNacrt
    {
        #region <<< Nastaveni (VFP properties NCanvas) >>>

        /// <summary> sirka kreslici plochy pro vypocet (VFP nCanvasWidth - VME19 Comment polozka 4) </summary>
        public int SirkaPlatna { get; set; } = 800;
        /// <summary> vyska kreslici plochy pro vypocet (VFP nCanvasHeight - VME19 Comment polozka 5) </summary>
        public int VyskaPlatna { get; set; } = 540;
        /// <summary> okraj kreslici plochy (VFP nCanvasMargin); svisla osa ho meni na 65 a zmena trva </summary>
        public double OkrajPlatna { get; set; } = 45;
        /// <summary> kreslit zabiraci rozmery (VFP lZabiracky) - krok 5 </summary>
        public bool Zabiracky { get; set; }
        /// <summary> informativni nacrt hrubovny bez zaseku a zaobleni (VFP lHrub) </summary>
        public bool Hrub { get; set; }
        /// <summary> psat ke kotam ciste rozmery misto oznaceni modulu (VFP lCiste) </summary>
        public bool Ciste { get; set; }
        /// <summary> posun X souradnice pri kresleni (VFP nPosunX) </summary>
        public double PosunX { get; set; }
        /// <summary> posun Y souradnice pri kresleni (VFP nPosunY) - nastavuje DataPrepV a BeforeDraw (PredKreslenim) </summary>
        public double PosunY { get; set; }
        /// <summary> pismo textu (VFP cFont) </summary>
        public string Pismo { get; set; } = "JIS-Lucida Console";
        /// <summary>
        /// minimalni prepoctena delka modulu v pixelech (VFP nModulMinL = 60)
        /// <br>VFP BeforeDraw ji pri vice nez 10 modulech snizi na 30 - BeforeDraw bezi az po DataPrepV, zmena tedy plati az od dalsiho Vytvor
        /// stejne instance (viz PredKreslenim)</br>
        /// </summary>
        public double ModulMinL { get; set; } = 60;

        /// <summary> typ nacrtu V vypoctovy / G graficky (VFP cTyp) - zde vzdy V </summary>
        protected string TypNacrtu = "V";

        #endregion

        #region <<< Stav vypoctu (VFP properties NCanvas) >>>

        internal double KuzelMinL = 70;         // VFP nKuzelMinL - minimalni delka kuzeloveho modulu
        internal double ModulMinA = 60;         // VFP nModulMinA - minimalni prepoctena sirka modulu
        internal double ModulMaxA = 400;        // VFP nModulMaxA
        internal double ModulMinD = 40;         // VFP nModulMinD - minimalni prepoctena sirka diry
        internal double ModulMaxD = 380;        // VFP nModulMaxD
        internal double AMax;                   // VFP nAMax - nejvetsi dosazena sirka modulu v pixelech
        internal double VykovekMaxL = 750;      // VFP nVykovekMaxL
        internal double Meritko;                // VFP nMeritko - prepocet mm na pixely

        internal double X1, Y1, X2, Y2;         // VFP nX1, nY1, nX2, nY2 - pracovni body

        internal string SmerSraf = "L";         // VFP cSrafy - aktualni sklon srafovani (Srafy1 ho strida)
        internal double SrafyVzd = 15;          // VFP nSrafyVzd - vzdalenost srafovacich car
        internal double VynaseciDelta = 5;      // VFP nVynaseciDelta - presah vynasecich car pres kotu
        internal double Sipka1 = 7;             // VFP nSipka1 - delka sipky koty
        internal double Sipka2 = 3;             // VFP nSipka2 - rozevreni sipky koty

        internal int PocetModulu;               // VFP nModulu - pocet modulu (bez nakovku)
        internal int PocetNakovku;              // VFP nNakovku
        internal double KotoucKoef = 1;         // VFP nKotoucKoef - zmenseni neokovaneho kotouce (jednou 0.8 = trva)
        internal double Pom;                    // VFP nPom - pomocny zasobnik

        // vodorovna osa
        internal double XStart = 45;            // VFP nXStart - pocatecni X podelneho vykovku
        internal double AktX;                   // VFP nX - leva X aktualniho modulu
        internal double OsaY = 350;             // VFP nAxis - Y souradnice osy vykovku
        internal double PresahOsy = 30;         // VFP nDeltaAxis
        internal double YKotaCelk = 130;        // VFP nYKotaCelk - Y koty celkove delky
        internal double YKota = 180;            // VFP nYKota - Y kot delek modulu
        internal double XKotaDelta = 27;        // VFP nXKotaDelta - X vzdalenost prumerove koty od zacatku modulu
        internal double XKotaDeltaKuzel1 = 30;  // VFP nXKotaDeltaKuzel1
        internal double XKotaDeltaKuzel2 = 10;  // VFP nXKotaDeltaKuzel2

        // svisla osa
        internal double YStart = 210;           // VFP nYStart - pocatecni Y svisleho vykovku
        internal double AktY;                   // VFP nY - spodni Y aktualniho modulu
        internal double YKotaPrum;              // VFP nYKotaPrum - Y koty prumeru
        internal double OsaX = 400;             // VFP nAxisX - X svisle osy
        internal double YKotaDeltaH = 45;       // VFP nYKotaDeltaH
        internal double YKotaDeltaS = 45;       // VFP nYKotaDeltaS

        // zabiracky (krok 5)
        internal double DeltaZ = 30;            // VFP nDeltaZ - svisla mezera mezi kotami zabiracek
        internal double DeltaZX = 12;           // VFP nDeltaZX
        internal double ZabiraciY1 = 10;        // VFP nZabiraciY1
        internal double ZabiraciY2 = 65;        // VFP nZabiraciY2

        /// <summary> VFP cursor Moduly s ukazatelem a aktivnim indexem </summary>
        internal ModulyKurzor Moduly;
        /// <summary> VFP cursor CelkR </summary>
        internal CelkoveRozmery CelkR = new CelkoveRozmery();
        /// <summary> VFP cursor Tmg - prvky v poradi vlozeni = poradi kresleni </summary>
        internal List<Prvek> Tmg = new List<Prvek>();

        /// <summary> aktualni zaznam cursoru Moduly (na EOF prazdny zaznam) </summary>
        internal Modul M => Moduly.M;

        #endregion

        #region <<< Verejne API >>>

        /// <summary>
        /// VFP NCanvas.DataPrepV - z modulu a celkovych rozmeru vytvori graficke prvky
        /// <br>do objektu Modul zapisuje jako VFP REPLACE: FA, FB, FL, FD, FX (pixely), FZkrac, FOzn, FFirst, FLast
        /// (FFirst / FLast jen nastavuje na true, nenuluje - VFP plni Moduly pred kazdym nacrtem znovu z tmv)</br>
        /// <br>poradi zaznamu seznamu = VFP RECNO(); kresli se podle FSort (svisla osa od konce)</br>
        /// </summary>
        public List<Prvek> Vytvor(IList<Modul> moduly, CelkoveRozmery celkR)
        {
            Moduly = new ModulyKurzor( moduly ?? new List<Modul>() );
            CelkR = celkR ?? new CelkoveRozmery();
            Tmg = new List<Prvek>();
            DataPrepV();
            return Tmg;
        }

        /// <summary>
        /// VFP NCanvas.BeforeDraw - cast, ktera meni stav objektu (vola VykovekKresleni pred kreslenim):
        /// <br>vice nez 10 modulu -> ModulMinL = 30 (projevi se az pri dalsim Vytvor), svisla osa -> PosunY a OkrajPlatna podle MAX(F1Y)</br>
        /// </summary>
        public void PredKreslenim(IList<Prvek> prvky)
        {
            if (TypNacrtu == "G" || Moduly == null)
                return;
            if (Moduly.Pocet > 10)       // pro velky pocet modulu
                ModulMinL = 30;          // snizim min. kreslenou delku modulu, aby se vsechny vesly
            Moduly.GoTop();
            if (Hod( M.FOsa ) == "S")
            {
                if (VyskaPlatna > 500)
                {
                    PosunY = -80;
                    // VFP 7.10.2022 - posun podle rozmeru obrazku (MAX nad prazdnym Tmg = NULL -> podminka neplati)
                    if (prvky != null && prvky.Count > 0)
                    {
                        int maxY = prvky.Max( p => p.Y1 );
                        if (VyskaPlatna < maxY)
                            PosunY = -50 - (maxY - VyskaPlatna);
                    }
                    OkrajPlatna = 65;
                }
                else
                    PosunY = 0;
            }
        }

        /// <summary>
        /// VFP libgnacrt TmgText - pridani textu do prvku mimo generator (VME19_FRM_REFRESH: nazev vykovku bez modulu, TmgText(200,390,..,"4"))
        /// </summary>
        public static void PridejText(List<Prvek> prvky, double x, double y, string text, string velikost = "2", bool svisly = false, int barva = 0)
        {
            prvky.Add( new Prvek( DalsiPoradi( prvky ), "5", x, y, svisly ? 17 : 0, 0, 0, 0, velikost, text, barva ) );
        }

        /// <summary> radek VFP cursoru TmpZ (VME_NACRT_TMPZ: DDN + DDM, poradi FDM02, FDN01) </summary>
        sealed class RadekZab
        {
            public string FDM02, FDM03, FDN01, FDN02;
            public int FDM04, FDM05, FDN03;
            public string FKey;
        }

        /// <summary> radek VFP cursoru TmpZX - jedna zabiraci kota </summary>
        sealed class KotaZab
        {
            public string FPoradi, FText1, FText = "";
            public double FY, FX1, FX2;
        }

        List<RadekZab> dataZabiracek = new List<RadekZab>();

        /// <summary>
        /// ulozene zabiracky pro kresleni do nacrtu (Zabiracky = true) - VFP VME_NACRT_TMPZ
        /// <br>jen uzavrene zabiracky; moduly v poradi FDM02, FDN01; osamocene FDN02 '1' (bez souseda '1') -> '0' jako VFP</br>
        /// </summary>
        public void NastavZabiracky(IEnumerable<Zabiracka> zabiracky, IEnumerable<ZabirackaModul> moduly)
        {
            var hl = (zabiracky ?? Enumerable.Empty<Zabiracka>()).Where( z => z.Uzavrena ).ToDictionary( z => z.Fz0 );
            dataZabiracek = (moduly ?? Enumerable.Empty<ZabirackaModul>())
                .Where( m => hl.ContainsKey( m.Fz0 ) )
                .Select( m => new RadekZab
                {
                    FDM02 = hl[ m.Fz0 ].Fz1,
                    FDM03 = hl[ m.Fz0 ].FTyp,
                    FDM04 = hl[ m.Fz0 ].FA,
                    FDM05 = hl[ m.Fz0 ].FB,
                    FDN01 = m.Fz2,
                    FDN02 = m.FVyb,
                    FDN03 = m.FDelka,
                    FKey = m.FKey
                } )
                .OrderBy( r => r.FDM02, StringComparer.Ordinal ).ThenBy( r => r.FDN01, StringComparer.Ordinal )
                .ToList();
            // VFP VME_NACRT_TMPZ: typ '1', ktery nesousedi s dalsim '1' (vznika opakovanou editaci ve Vykovku), je ve skutecnosti '0'
            var d = dataZabiracek;
            if (d.Count == 1 && d[ 0 ].FDN02 == "1")
                d[ 0 ].FDN02 = "0";
            else
                for (int i = 0; i < d.Count; i++)
                {
                    if (d[ i ].FDN02 != "1")
                        continue;
                    bool predchozi = i > 0 && d[ i - 1 ].FDN02 == "1";
                    bool dalsi = i < d.Count - 1 && d[ i + 1 ].FDN02 == "1";
                    if (!predchozi && !dalsi)
                        d[ i ].FDN02 = "0";
                }
        }

        /// <summary>
        /// zabiracky (VFP NCanvas.Zabiracky / NaplnTmpZX / PosledniZ / NeniVedle1, vetev ZDAS) - kota pres moduly zabiracky,
        /// radek zabiracky = VyskaPlatna - poradi * DeltaZ, vlevo prurez; vola se na konci Vytvor, je-li Zabiracky = true
        /// <br>C# oproti VFP: modul zabiracky se paruje primo podle klice (VFP prochazel TmpZ a TmpZ1 soubezne - chybejici modul posunul vsechny dalsi)</br>
        /// </summary>
        protected virtual void KresliZabiracky()
        {
            var pixely = Moduly.Vse.Where( m => Hod( m.FTypNak ) != "K" ).GroupBy( m => m.FKey ).ToDictionary( g => g.Key, g => g.First() );
            var d = dataZabiracek.Where( r => pixely.ContainsKey( r.FKey ) ).ToList();
            var koty = new List<KotaZab>();
            bool zac = false;
            int delka = 0;

            string Prurez(RadekZab r)
            {
                switch (r.FDM03)
                {
                    case "D": return "`" + r.FDM04;
                    case "H": return "8hr" + r.FDM04;
                    case "Q": return Str( r.FDM04 ) + "x" + Str( r.FDM05 );
                    default: return "??? " + r.FDM04;
                }
            }
            bool PosledniZ(int i) => i + 1 >= d.Count || d[ i + 1 ].FDM02 != d[ i ].FDM02 || d[ i + 1 ].FDN02 != "1";
            bool NeniVedle1(int i)
            {
                bool p = i == 0 || d[ i - 1 ].FDM02 != d[ i ].FDM02 || (d[ i - 1 ].FDN02 != "1" && d[ i - 1 ].FDN02 != "3");
                bool z = i + 1 >= d.Count || d[ i + 1 ].FDM02 != d[ i ].FDM02 || d[ i + 1 ].FDN02 != "1";
                return p && z;
            }
            KotaZab Nova(RadekZab r, Modul m)
            {
                var k = new KotaZab
                {
                    FPoradi = r.FDM02,
                    FText1 = Prurez( r ),
                    FY = VyskaPlatna - (int.TryParse( r.FDM02, out int n ) ? n : 0) * DeltaZ,
                    FX1 = m.FX,
                    FX2 = m.FX + m.FL
                };
                koty.Add( k );
                return k;
            }

            for (int i = 0; i < d.Count; i++)
            {
                RadekZab r = d[ i ];
                Modul m = pixely[ r.FKey ];
                if (r.FDN02 == "0" || (r.FDN02 == "1" && NeniVedle1( i )))     // kota jen pres jeden modul
                {
                    Nova( r, m ).FText = Str( r.FDN03 );
                    delka = 0;
                }
                else if (r.FDN02 == "1")        // kota pres nekolik modulu
                {
                    KotaZab k = koty.Count > 0 ? koty[ koty.Count - 1 ] : null;
                    if (zac && k != null)
                    {
                        delka += r.FDN03;
                        if (PosledniZ( i ))
                        {
                            zac = false;
                            k.FX2 = k.FX2 == 0 ? m.FX + m.FL : k.FX2 + m.FL;
                            k.FText = Str( delka );
                            delka = 0;
                        }
                        else
                            k.FX2 += m.FL;
                    }
                    else
                    {
                        zac = true;
                        delka = r.FDN03;
                        Nova( r, m );
                    }
                }
                else if (r.FDN02 == "3")        // jako 1, ale zacina nova kota
                {
                    zac = true;
                    delka = r.FDN03;
                    Nova( r, m );
                }
                // 2 - vynechany modul
            }

            string poradi = null;
            foreach (KotaZab k in koty)
            {
                if (poradi != k.FPoradi)
                {
                    TmgText( DeltaZX, k.FY + 5, k.FText1.Trim(), "4" );     // prurez na zacatku radku zabiracky
                    poradi = k.FPoradi;
                }
                X1 = k.FX1;
                X2 = k.FX2;
                Y1 = k.FY;
                Y2 = Y1;
                Kota( k.FText.Trim(), "", "", "" );
                TmgCara( "2", k.FX1, k.FY - 15, k.FX1, k.FY + 5 );          // vynaseci cary
                TmgCara( "2", k.FX2, k.FY - 15, k.FX2, k.FY + 5 );
            }
        }

        #endregion

        #region <<< Pomocne funkce VFP >>>

        /// <summary> hodnota znakoveho pole bez mezer vpravo (VFP pole C(n) je doplnene mezerami) </summary>
        internal static string Hod(string s) => (s ?? "").TrimEnd();

        /// <summary>
        /// VFP: hodnota $ mnozina
        /// <br>prazdne pole C(1) je ve VFP mezera a ta v mnozine neni -> .F.</br>
        /// </summary>
        internal static bool V(string hodnota, string mnozina)
        {
            string h = Hod( hodnota );
            return h.Length > 0 && mnozina.Contains( h );
        }

        internal static bool Prazdne(string s) => string.IsNullOrWhiteSpace( s );

        /// <summary> VFP ROUND(x, 0) </summary>
        internal static double R(double x) => Math.Round( x, 0, MidpointRounding.AwayFromZero );

        /// <summary> VFP INT() </summary>
        internal static double Int(double x) => Math.Truncate( x );

        /// <summary> VFP TRIMSTR / ALLTRIM(STR(x)) </summary>
        internal static string Str(double x) => Vfp.Str( x );

        /// <summary> VFP xModul - kovany rozmer (nulovy -> cisty), typ C = cisty </summary>
        internal double XModul(string rozmer, string typ = "K")
        {
            Modul m = M;
            int c, k;
            switch (rozmer)
            {
                case "A": c = m.FAc; k = m.FAk; break;
                case "B": c = m.FBc; k = m.FBk; break;
                case "L": c = m.FLc; k = m.FLk; break;
                case "D": c = m.FDc; k = m.FDk; break;
                default: throw new ArgumentException( rozmer );
            }
            if (typ == "C")
                return c;
            return k == 0 ? c : k;
        }

        /// <summary> VFP xcModul - ALLTRIM(STR(pole)); u tolerance prazdne, jsou-li obe tolerance nulove </summary>
        internal string XcModul(string pole)
        {
            Modul m = M;
            pole = pole.ToUpperInvariant();
            string r = pole.Substring( 1, 1 );       // A / B / L / D
            double tp, tm;
            switch (r)
            {
                case "A": tp = m.FAtp; tm = m.FAtm; break;
                case "B": tp = m.FBtp; tm = m.FBtm; break;
                case "L": tp = m.FLtp; tm = m.FLtm; break;
                default: tp = m.FDtp; tm = m.FDtm; break;
            }
            string druh = pole.Substring( 2 );
            switch (druh)
            {
                case "K": return Str( XModulPole( r, false ) );
                case "C": return Str( XModulPole( r, true ) );
                case "TP": return tp == 0 && tm == 0 ? "" : Str( tp );
                case "TM": return tp == 0 && tm == 0 ? "" : Str( tm );
                default: throw new ArgumentException( pole );
            }
        }

        int XModulPole(string rozmer, bool cisty)
        {
            Modul m = M;
            switch (rozmer)
            {
                case "A": return cisty ? m.FAc : m.FAk;
                case "B": return cisty ? m.FBc : m.FBk;
                case "L": return cisty ? m.FLc : m.FLk;
                default: return cisty ? m.FDc : m.FDk;
            }
        }

        /// <summary> VFP xGN_VyskaTextu - vyska pisma (tucne) v pixelech </summary>
        internal int VyskaTextu(float velikost, bool jenNadLinkou = false)
        {
            using (Font f = VykovekKresleni.NovePismo( Pismo, velikost ))
                return MetrikaPisma.Vyska( f, jenNadLinkou );
        }

        /// <summary> VFP xGN_DelkaTextu - delka textu (tucne) v pixelech + 1 </summary>
        internal int DelkaTextu(string text, float velikost)
        {
            text = text ?? "";
            // VFP: znak prumeru nebo plus-minus na zacatku se meri jako "o"
            if (text.Length > 0 && (text[ 0 ] == 'ø' || text[ 0 ] == '±'))
                text = "o" + text.Substring( 1 );
            using (Font f = VykovekKresleni.NovePismo( Pismo, velikost ))
                return MetrikaPisma.Delka( text, f );
        }

        /// <summary> VFP TmgPoradi - poradi dalsiho prvku (VAL(posledni FPoradi) + 1) </summary>
        static string DalsiPoradi(List<Prvek> prvky)
        {
            int n = 0;
            if (prvky.Count > 0)
            {
                string s = (prvky[ prvky.Count - 1 ].Poradi ?? "").Trim();
                int i = 0;
                while (i < s.Length && char.IsDigit( s[ i ] ))
                    i++;
                if (i > 0)
                    n = int.Parse( s.Substring( 0, i ) );
            }
            return (n + 1).ToString( "0000" );
        }

        #endregion

        #region <<< Vkladani prvku (VFP libgnacrt Tmg*) >>>

        /// <summary> VFP TmgCara - usecka; sila se uklada do F3X (pri kresleni se nepouzije) </summary>
        internal void TmgCara(string cara, double x1, double y1, double x2, double y2, double sila = 0)
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "2", x1, y1, x2, y2, sila, 0, cara, "", M.FColor ) );

        /// <summary> VFP TmgFillTriangle - vyplneny (bily) trojuhelnik </summary>
        internal void TmgFillTriangle(double x1, double y1, double x2, double y2, double x3, double y3, string vypln = "0")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "B", x1, y1, x2, y2, x3, y3, vypln, "", M.FColor ) );

        /// <summary> VFP TmgText - text vodorovny (F2X 0) nebo 'stary' svisly (F2X 17) </summary>
        internal void TmgText(double x, double y, string text, string velikost = "2", bool svisly = false)
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "5", x, y, svisly ? 17 : 0, 0, 0, 0, velikost, text ?? "", M.FColor ) );

        /// <summary> VFP TmgTextV - vodorovny text </summary>
        internal void TmgTextV(double x, double y, string text, string velikost = "2")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "5", x, y, 0, 0, 0, 0, velikost, text ?? "", M.FColor ) );

        /// <summary> VFP TmgTextS - 'novy' svisly text (F2X 1) </summary>
        internal void TmgTextS(double x, double y, string text, string velikost = "2")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "5", x, y, 1, 0, 0, 0, velikost, text ?? "", M.FColor ) );

        /// <summary> VFP TmgOblouk - kruhovy oblouk </summary>
        internal void TmgOblouk(double x, double y, double r, double uhelStart, double uhelKonec, string cara = "2")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "4", x, y, r, uhelStart, uhelKonec, 0, cara, "", M.FColor ) );

        /// <summary> VFP TmgEOblouk - elipticky oblouk (stred, sirka, vyska, uhel od, uhel oblouku) </summary>
        internal void TmgEOblouk(double x, double y, double sirka, double vyska, double uhelStart, double uhelRozsah, string cara = "2")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "7", x, y, sirka, vyska, uhelStart, uhelRozsah, cara, "", M.FColor ) );

        /// <summary> VFP TmgESrafy - srafy v elipticke vyseci </summary>
        internal void TmgESrafy(double x, double y, double sirka, double vyska, double uhelStart, double uhelRozsah, string srafy = "2")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "8", x, y, sirka, vyska, uhelStart, uhelRozsah, srafy, "", M.FColor ) );

        /// <summary> VFP TmgSrafy - srafovany obdelnik </summary>
        internal void TmgSrafy(double x1, double y1, double x2, double y2, string srafy = "3")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "9", x1, y1, x2, y2, 0, 0, srafy, "", M.FColor ) );

        /// <summary> VFP Tmg3Srafy - srafovany trojuhelnik </summary>
        internal void Tmg3Srafy(double x1, double y1, double x2, double y2, double x3, double y3, string srafy = "3")
            => Tmg.Add( new Prvek( DalsiPoradi( Tmg ), "A", x1, y1, x2, y2, x3, y3, srafy, "", M.FColor ) );

        #endregion

        #region <<< DataPrepV >>>

        /// <summary> VFP NCanvas.DataPrepV </summary>
        void DataPrepV()
        {
            ModulyKurzor k = Moduly;
            bool svisly = false;     // VFP lSvisly (LOCAL = .F.)

            // inicializace property, ktere meni Uprava a Prepocet
            PocetModulu = 0;
            PocetNakovku = 0;
            AMax = 0;

            if (TypNacrtu != "G")
            {
                k.GoTop();
                if (Hod( M.FOsa ) == "S")
                {
                    if (VyskaPlatna > 500)
                    {
                        PosunY = -110;
                        OkrajPlatna = 65;
                    }
                    else
                        PosunY = 0;
                }
            }

            // vypocet a uprava prepoctenych rozmeru modulu
            Uprava();

            // VFP TmgCreEmpty
            Tmg = new List<Prvek>();

            // osa vykovku
            if (k.Pocet > 0)
            {
                double pom = Lcelk();
                k.GoTop();
                if (pom == 0)
                {
                    // osu nekreslit
                }
                else if (Hod( M.FOsa ) == "V")
                {
                    svisly = false;
                    Tmg.Add( new Prvek( "01", "2", XStart - 20, OsaY, XStart + 20 + pom, OsaY, 0, 0, "3", "", 0 ) );   // cerchovana
                    AktX = XStart;
                }
                else if (Hod( M.FOsa ) == "S")
                {
                    svisly = true;
                    Tmg.Add( new Prvek( "01", "2", OsaX, YStart - 20, OsaX, YStart + 20 + pom, 0, 0, "3", "", 0 ) );
                    YKotaPrum = YStart;
                    AktY = YStart;
                }
            }

            // plneni prvku podle jednotlivych modulu - svisla osa od konce (odspodu)
            k.GoTop();
            k.NastavPoradi( Hod( M.FOsa ) == "S" );

            k.GoTop();
            while (!k.Eof)
            {
                if (M.FKresli)
                {
                    M.FFirst = true;
                    break;
                }
                k.Skip( 1 );
            }

            k.GoBottom();
            while (!k.Bof)
            {
                if (M.FKresli)
                {
                    M.FLast = true;
                    break;
                }
                k.Skip( -1 );
            }

            k.GoTop();
            double predchAk = M.FAk;    // VFP nPredchAk
            double naslAk;              // VFP nNaslAk
            int i = 0;
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                i++;
                if (!M.FKresli)     // nakovky typu K se nekresli
                    continue;
                string typ = Hod( M.FTyp );
                string rez = Hod( M.FRez );
                if (typ == "D" && rez == "1")           // prumer - rez
                {
                    Prumer( true, true, false );
                    predchAk = M.FAk;
                }
                else if (typ == "Q" && rez == "1")      // kvadrat - rez
                    Kvadrat( 0, true, false );
                else if (typ == "D")                    // prumer
                {
                    Prumer();
                    predchAk = M.FAk;
                }
                else if (typ == "Q")                    // kvadrat
                    Kvadrat();
                else if (typ == "N" || typ == "E")      // nakovek prumerovy (E derovany zaves)
                {
                    if (i < k.Pocet)
                    {
                        k.Skip( 1 );
                        naslAk = M.FAk;
                        k.Skip( -1 );
                    }
                    else
                        naslAk = M.FAk;
                    bool koty = predchAk != M.FAk || naslAk != M.FAk;
                    if (typ == "N")
                        Prumer( true, true, koty );
                    else
                        Prumer( true, true, koty, true );
                }
                else if (typ == "Y" || typ == "F")      // nakovek kvadrat
                    Kvadrat( 0, true, false );
                else if (typ == ">" || typ == "<")      // kuzel
                    Kuzel();
                else if (typ == "a" && rez == "1")      // rez - pouzdro
                    Pouzdro( "5" );
                else if (typ == "a")                    // pouzdro
                    Pouzdro();
                else if (typ == "b")                    // nakovek pouzdra
                    Pouzdro( "5" );
                else if (typ == "c")                    // kotouc okovany se svislou osou
                    Kotouc( "O" );
                else if (typ == "d")                    // kotouc neokovany se svislou osou
                    Kotouc( "N" );
                else if (typ == "e")                    // krouzek okovany
                    Krouzek( "O" );
                else if (typ == "f")                    // krouzek neokovany
                    Krouzek( "N" );
                else if (typ == "g")                    // nakovek 'kotoucovy' - podle sousedniho modulu
                {
                    if (XxOkovany())
                        Kotouc( "O", "5" );
                    else
                        Kotouc( "N", "5" );
                }
                else if (typ == "k")                    // nakovek 'krouzkovy'
                {
                    if (XxOkovany())
                        Krouzek( "O", "5" );
                    else
                        Krouzek( "N", "5" );
                }
                else if (typ == "h")                    // kuzelove pouzdro - vetsi prumer vlevo
                    KPouzdro1( "3", "LP" );
                else if (typ == "j")
                    KPouzdro1( "3", "P" );
                else if (typ == "i")                    // kuzelove pouzdro - vetsi prumer vpravo
                    KPouzdro2( "3", "L" );
                // O, M, X, R, T, U, V, S, P - nekresli se
            }

            MistniZk();     // mistni zkousky (symbolicky, vzdy nahore)

            // kota celkove delky
            if (svisly)
            {
                if (VitModulu() > 1)
                    KotaCelkS();
            }
            else
            {
                // 9.10.19 do celkove delky pocitat nakovky ve 100% kusu
                int n100 = k.Vse.Count( m => m.FNak2 == 100 );
                if (PocetModulu + n100 > 1)
                    KotaCelkV();
            }

            if (Zabiracky)
                KresliZabiracky();
        }

        /// <summary> VFP NCanvas.KotaCelkV - celkova kota vodorovna </summary>
        void KotaCelkV()
        {
            ModulyKurzor k = Moduly;
            bool kn;
            double lnak100 = 0;
            double xx1 = XStart;

            k.GoTop();
            while (!k.Eof)      // preskoceni nakovku
            {
                kn = M.FNakovek && M.FNak2 == 100;
                if (!M.FNakovek || kn)
                    break;
                xx1 += M.FL;
                k.Skip( 1 );
            }

            double xx2 = xx1;
            while (!k.Eof)
            {
                kn = M.FNakovek && M.FNak2 == 100;
                if (M.FNakovek && !kn)
                    break;
                xx2 += M.FL;
                k.Skip( 1 );
            }

            // schvalne na EOF, aby posledni modul neovlivnil barvu koty
            while (!k.Eof)
                k.Skip( 1 );

            TmgCara( "2", xx1, YKotaCelk - 5, xx1, YKota );   // vynaseci cara zleva
            TmgCara( "2", xx2, YKotaCelk - 5, xx2, YKota );   // vynaseci cara zprava

            X1 = xx1;
            Y1 = YKotaCelk;
            X2 = xx2;
            Y2 = YKotaCelk;

            // secteni delek nakovku u 100% vykovku (FKresli - kvuli kovanym vzorkum)
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
                if (M.FNakovek && M.FNak2 == 100 && M.FKresli)
                    lnak100 += M.FLk;
            Kota( Str( CelkR.FLk + lnak100 ) + " +" + Str( CelkR.FLtp ) + " -" + Str( CelkR.FLtm ) );
        }

        /// <summary> VFP NCanvas.VitModulu (ZDAS = nModulu; GOTO RECNO jako VFP) </summary>
        int VitModulu()
        {
            int rec = Moduly.Recno;
            if (rec > Moduly.Pocet)
                rec = Moduly.Pocet;     // VFP: z EOF skoci na posledni fyzicky zaznam
            int n = PocetModulu;
            Moduly.Goto( rec );
            return n;
        }

        /// <summary> VFP NCanvas.KotaCelkS - celkova kota svisla </summary>
        void KotaCelkS()
        {
            ModulyKurzor k = Moduly;
            double yy1 = YStart;
            double xKotaCelk = OsaX + AMax / 2 + 3.5 * XKotaDelta;

            k.GoTop();
            while (!k.Eof)      // preskoceni nakovku
            {
                if (!M.FNakovek)
                    break;
                yy1 += M.FL;
                k.Skip( 1 );
            }
            double yy2 = yy1;
            while (!k.Eof)
            {
                if (M.FNakovek)
                    break;
                yy2 += M.FL;
                k.Skip( 1 );
            }
            double lCelk = CelkR.FLk;

            // schvalne na EOF, aby posledni modul neovlivnil barvu koty
            while (!k.Eof)
                k.Skip( 1 );

            // VFP: Moduly.FA je na EOF 0 -> vynaseci cary konci na ose
            TmgCara( "2", xKotaCelk + VynaseciDelta, yy1, OsaX + M.FA / 2.0, yy1 );   // spodni
            TmgCara( "2", xKotaCelk + VynaseciDelta, yy2, OsaX + M.FA / 2.0, yy2 );   // horni

            X1 = xKotaCelk;
            Y1 = yy1;
            X2 = X1;
            Y2 = yy2;
            Kota( Str( lCelk ) + "  +" + Str( CelkR.FLtp ) + " -" + Str( CelkR.FLtm ) );
        }

        #endregion

        #region <<< Uprava, prepocet meritka >>>

        /// <summary> VFP NCanvas.Uprava - meritko, prepoctene rozmery modulu, oznaceni modulu; vraci celkovou delku v mm </summary>
        double Uprava()
        {
            ModulyKurzor k = Moduly;
            const int itMax = 100;      // VFP nItMax
            int it;
            double lCelk = 0, lMax = 0, lMin = 99999, aMax = 0, aMin = 99999;
            bool dira = false;
            int pouzdra = 0, kuzely = 0;
            double meritkoDel, meritkoSir;

            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                if (M.FNakovek)
                    PocetNakovku++;
                else
                    PocetModulu++;
                if (V( M.FTyp, "><hji" ))
                    kuzely++;
                if (V( M.FTyp, "abhji" ))
                    pouzdra++;
            }

            // celkova delka, max. a min. delka a sirka modulu (lMax, lMin, aMin VFP dale nepouziva)
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                if (!M.FKresli)
                    continue;
                lCelk += XModul( "L" );
                if (XModul( "L" ) > lMax)
                    lMax = XModul( "L" );
                lMin = Math.Min( lMin, XModul( "L" ) );
                aMax = Math.Max( aMax, XModul( "A" ) );
                if (V( M.FTyp, "<>" ))
                    aMax = Math.Max( aMax, XModul( "B" ) );
                aMin = Math.Min( aMin, XModul( "A" ) );
                if (V( M.FTyp, "<>" ))
                    aMin = Math.Min( aMin, XModul( "B" ) );
                if (XModul( "D" ) != 0)
                    dira = true;
            }

            // oznaceni modulu
            k.NastavPoradi( false );
            int iNakovku = 0, iModulu = 0;
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                string ozn;
                if (M.FNakovek)
                {
                    iNakovku++;
                    ozn = "N" + (PocetNakovku > 1 ? iNakovku.ToString() : "");
                }
                else
                {
                    iModulu++;
                    string c = PocetModulu > 1 ? iModulu.ToString() : "";
                    string typ = Hod( M.FTyp );
                    if (typ == "Q")
                        ozn = "Q" + c;
                    else if (typ == "<")
                        ozn = "d" + c + "/D" + c;
                    else if (typ == ">")
                        ozn = "D" + c + "/d" + c;
                    else
                        ozn = "D" + c;
                }
                M.FOzn = ozn.Length > 5 ? ozn.Substring( 0, 5 ) : ozn;     // VFP FOzn C(5)
            }

            // vypocet meritka
            k.GoTop();
            if (Hod( M.FOsa ) == "V")      // vodorovna
            {
                ModulMaxA = Math.Max( 2 * (VyskaPlatna - OsaY - 2 * OkrajPlatna), 2 * (500 - OsaY - 2 * OkrajPlatna) );
                ModulMaxA = Math.Min( 2 * ModulMaxA, 250 );
                VykovekMaxL = Math.Max( SirkaPlatna - 2 * OkrajPlatna - 2 * PresahOsy, 800 - 2 * OkrajPlatna - 2 * PresahOsy ) + 20;
                if (pouzdra > 0)
                    VykovekMaxL -= 2 * XKotaDelta;
                if (kuzely > 0)
                    VykovekMaxL -= 2 * XKotaDelta;

                meritkoDel = lCelk <= 0 ? 0 : VykovekMaxL / lCelk;
                meritkoSir = aMax <= 0 ? 0 : ModulMaxA / aMax;
                Meritko = Math.Min( meritkoDel, meritkoSir );
                XStart = R( SirkaPlatna / 2.0 - Meritko * lCelk / 2 );
            }
            else      // svisla osa (i prazdne Moduly)
            {
                ModulMaxA = SirkaPlatna - 2 * OkrajPlatna - 4 * XKotaDelta;
                VykovekMaxL = VyskaPlatna - 2 * OkrajPlatna - 2 * PresahOsy;
                if (dira)
                    VykovekMaxL -= YKotaDeltaS;
                if (PocetModulu == 1)
                    VykovekMaxL -= YKotaDeltaS;
                if (PocetModulu == 2)
                    VykovekMaxL -= YKotaDeltaS + YKotaDeltaH;
                if (PocetModulu == 3)
                    VykovekMaxL -= 2 * YKotaDeltaS + YKotaDeltaH;

                meritkoDel = lCelk <= 0 ? 0 : VykovekMaxL / lCelk;
                meritkoSir = aMax <= 0 ? 0 : ModulMaxA / aMax;
                Meritko = Math.Min( meritkoDel, meritkoSir );
                YStart = R( VyskaPlatna - Meritko * lCelk - 30 );
            }

            // uprava rozmeru
            Prepocet( Meritko, true );

            // VFP: po SCAN v Prepocet je ukazatel na EOF -> FOsa je prazdne -> vzdy vetev svisle osy (nXStart se znovu nepocita)
            if (Hod( M.FOsa ) == "V")
                XStart = R( SirkaPlatna / 2.0 - Meritko * lCelk / 2 );
            else
                YStart = R( VyskaPlatna - Meritko * lCelk - 30 );

            // uprava prumeru
            k.GoTop();
            it = 0;
            while (!TestR())
            {
                Meritko = 1.1 * Meritko;
                Prepocet( Meritko, false );
                it++;
                if (it > itMax)
                    break;
            }

            // uprava delek
            bool lret = false;
            k.GoTop();
            if (Hod( M.FOsa ) == "V")      // vodorovna osa
            {
                // VFP: ICASE(moduly.fdk>0,40,0) se vyhodnoti az po Lcelk() (SCAN -> EOF) -> vzdy 0; C# vyhodnocuje zleva stejne
                it = 0;
                while (Lcelk() > VykovekMaxL - (M.FDk > 0 ? 40 : 0))
                {
                    if (ZkratL() && !lret)
                    {
                        lret = true;
                        if (TestR())
                        {
                            // VFP: MinMeritko nema RETURN -> vraci vzdy .T.
                            if (MinMeritko())
                                Prepocet( Meritko, false );     // nejmensi prumer upravi na minimalni rozmer - nove meritko
                        }
                        k.GoTop();
                    }
                    it++;
                    if (it > itMax)
                        break;
                }

                k.GoTop();
                // uprava prepoctenych rozmeru na max. vyuziti kreslici plochy
                int pojistka = 0;      // VFP nema - pri nulovych rozmerech by cyklus nikdy neskoncil
                while (!TestRMax() && !(Lcelk() >= VykovekMaxL - (M.FDk > 0 ? 40 : 0)) && pojistka++ < 1000)
                    Prepocet2( 1.1 );       // o 10 % zvetsim vsechny kreslici rozmery

                pojistka = 0;
                while (TestR() && (Lcelk() >= VykovekMaxL - (M.FDk > 0 ? 40 : 0)) && pojistka++ < 1000)
                    Prepocet2( 0.9 );       // o 10 % zmensim

                Prepocet3();
            }

            return lCelk;
        }

        /// <summary> VFP NCanvas.MinMeritko - meritko z minimalniho prumeru (VFP: bez RETURN = vraci .T.) </summary>
        bool MinMeritko()
        {
            var a = Moduly.Vse.Where( m => m.FKresli ).Select( m => (int?)m.FAk ).Min() ?? 0;
            double lMin = a;
            if (lMin > 0)
                Meritko = ModulMinA / lMin;
            return true;
        }

        /// <summary> VFP NCanvas.Prepocet - prepocet rozmeru modulu meritkem (FL, FA, FB, FD, FX) </summary>
        void Prepocet(double meritko, bool zmena)
        {
            ModulyKurzor k = Moduly;
            double x = XStart;
            double meritkoPuv = meritko;
            int nModulu = 0;        // pocet kreslenych modulu
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
                if (M.FKresli)
                    nModulu++;

            if (zmena)
            {
                // VFP: nLMin = 0 (vysledek dotazu na MIN(FAk) je zakomentovan) -> uprava podle min. prumeru nikdy neplati

                // VFP: ukazatel je po SCAN na EOF -> FOsa prazdne -> vetev plati i pro vodorovnou osu
                if (!(Hod( M.FOsa ) == "V"))
                {
                    double lMin = Moduly.Vse.Where( m => m.FKresli && !m.FNakovek ).Select( m => (int?)m.FLk ).Min() ?? 0;
                    double nL = R( lMin * meritko );
                    if (nL > 0 && nL < ModulMinL)
                    {
                        meritko = ModulMinL / lMin;

                        // vejde se nacrt s upravenym meritkem (delka vykovku)? - St. 12.7.2016
                        double sumL = Moduly.Vse.Sum( m => (double)m.FLk );
                        int vFk = VyskaTextu( 14 );
                        int vFc = VyskaTextu( 12, true );
                        if (sumL * meritko > (VyskaPlatna - YKotaDeltaH - nModulu * YKotaDeltaS - 20 - vFk - vFc))
                            meritko = meritkoPuv;

                        // vejde se nacrt s upravenym meritkem (prumer vykovku)? - St. 05.03.2019
                        double maxA = Moduly.Vse.Max( m => (double)m.FAk );
                        if (maxA * meritko > (SirkaPlatna - YKotaDeltaH - 1 * YKotaDeltaS - 20 - vFk - vFc))
                            meritko = meritkoPuv;
                    }
                }
            }

            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                if (!M.FKresli)
                    continue;
                bool vodorovna = Hod( M.FOsa ) == "V";
                double minL = V( M.FTyp, "><" ) ? KuzelMinL : ModulMinL;

                // delka modulu L
                double nL = R( XModul( "L" ) * meritko );
                if (nL > 0 && nL < minL)
                    nL = minL;
                M.FL = Vfp.N( nL );

                // rozmer A
                double nA = R( XModul( "A" ) * meritko );
                if (!vodorovna)
                {
                    if (nA < ModulMinA)
                        nA = ModulMinA;
                    if (nA > ModulMaxA)
                        nA = ModulMaxA;
                    if (nA > AMax)
                        AMax = nA;
                }
                M.FA = Vfp.N( nA );

                // rozmer B
                M.FB = Vfp.N( R( XModul( "B" ) * meritko ) );

                // dira D
                double nD = R( XModul( "D" ) * meritko );
                if (!vodorovna)
                {
                    if (nD < ModulMinD)
                        nD = ModulMinD;
                    if (nD > ModulMaxD)
                        nD = ModulMaxD;
                }
                M.FD = Vfp.N( nD );

                // souradnice X
                if (vodorovna)
                {
                    M.FX = Vfp.N( x );
                    x += M.FL;
                }

                // nejvetsi dosazeny prumer v pixelech (svisla osa viz vyse)
                if (vodorovna && meritko * XModul( "A" ) > AMax)
                    AMax = meritko * XModul( "A" );

                M.FZkrac = false;
            }

            Meritko = meritko;
        }

        /// <summary> VFP NCanvas.Prepocet2 - zmena prepoctenych rozmeru koeficientem (sloupce N(5) zaokrouhli) </summary>
        void Prepocet2(double koef)
        {
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
            {
                if (!M.FKresli)
                    continue;
                M.FA = Vfp.N( M.FA * koef );
                M.FB = Vfp.N( M.FB * koef );
                M.FD = Vfp.N( M.FD * koef );
                M.FL = Vfp.N( M.FL * koef );
            }
        }

        /// <summary> VFP NCanvas.Prepocet3 - opravi pocatky modulu </summary>
        void Prepocet3()
        {
            double x = XStart;
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
            {
                if (!M.FKresli)
                    continue;
                M.FX = Vfp.N( x );
                x += M.FL;
            }
        }

        /// <summary> VFP NCanvas.TestR - .F., pokud vice prumeru dosahlo minimalniho prepocteneho rozmeru </summary>
        bool TestR()
        {
            int i = 0;
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
            {
                if (M.FKresli && M.FA <= ModulMinA && VicePrumeru( Moduly.Recno ))
                    i++;
            }
            return !(i > 1);
        }

        /// <summary> VFP NCanvas.TestRMax - .T., pokud nektery prumer dosahl maximalniho rozmeru </summary>
        bool TestRMax()
        {
            int i = 0;
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
                if (M.FKresli && M.FA >= ModulMaxA)
                    i++;
            return i > 0;
        }

        /// <summary> VFP NCanvas.VicePrumeru - jiny modul se stejnym prepoctenym a jinym skutecnym prumerem </summary>
        bool VicePrumeru(int rec)
        {
            bool ret = false;
            Moduly.Goto( rec );
            double nA = M.FA;
            double nAk = XModul( "A" );
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
            {
                if (M.FKresli && Moduly.Recno != rec && M.FA == nA && XModul( "A" ) != nAk)
                {
                    ret = true;
                    break;
                }
            }
            Moduly.Goto( rec );
            return ret;
        }

        /// <summary> VFP NCanvas.lcelk - celkova prepoctena delka vykovku (konci na EOF) </summary>
        double Lcelk()
        {
            double l = 0;
            for (Moduly.GoTop(); !Moduly.Eof; Moduly.Skip( 1 ))
                if (M.FKresli)
                    l += M.FL;
            return l;
        }

        /// <summary> VFP NCanvas.ZkratL - zkraceni nejdelsiho modulu </summary>
        bool ZkratL()
        {
            ModulyKurzor k = Moduly;
            int zkrac = k.Vse.Count( m => m.FZkrac );
            bool ret = false, nak = false;
            double proc = 0.9;
            int rec = 0;
            double lMax = 0;
            for (k.GoTop(); !k.Eof; k.Skip( 1 ))
            {
                if (!M.FKresli)
                    continue;
                if (M.FZkrac)
                {
                    if (Int( M.FL * proc ) > ModulMinL + 20)
                    {
                        lMax = M.FL;
                        rec = k.Recno;
                        break;
                    }
                }
                else if (M.FNakovek && zkrac > 0 && !M.FZkrac && M.FL > ModulMinL + 20)
                {
                    proc = 1 / (M.FL / (ModulMinL + 20));
                    lMax = M.FL;
                    rec = k.Recno;
                    nak = true;
                    break;
                }
                else if (M.FL > lMax)
                {
                    lMax = M.FL;
                    rec = k.Recno;
                }
            }

            if (nak || Int( lMax * proc ) > ModulMinL + 20)
            {
                k.Goto( rec );
                M.FL = (int)Int( M.FL * proc );
                M.FZkrac = true;
                ret = true;
            }
            return ret;
        }

        #endregion

        #region <<< Moduly s vodorovnou osou >>>

        /// <summary> VFP NCanvas.Prumer - valcovy modul (i obrys kvadratu a nakovku) </summary>
        void Prumer(bool znakPrum = true, bool srafy = false, bool koty = true, bool dira = false)
        {
            double xx1, xx2, yy1, yy2;
            double pulA = R( M.FA / 2.0 );

            xx1 = AktX;

            // leva svisla cara
            X1 = AktX;
            Y1 = OsaY - pulA;
            yy1 = Y1;
            X2 = X1;
            Y2 = OsaY + pulA;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // prava svisla cara
            X1 = AktX + M.FL;
            Y1 = OsaY - pulA;
            X2 = X1;
            Y2 = OsaY + pulA;
            xx2 = X2;
            yy2 = Y2;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // spodni vodorovna cara
            X1 = AktX;
            Y1 = OsaY - pulA;
            X2 = X1 + M.FL;
            Y2 = Y1;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // horni vodorovna cara
            X1 = AktX;
            Y1 = OsaY + pulA;
            X2 = X1 + M.FL;
            Y2 = Y1;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // zaseky (ne u informativniho nacrtu hrubovny)
            if (!Hrub)
            {
                if (V( M.FZasek, "LO" ))     // zasek zleva nebo z obou stran
                {
                    X1 = xx1;
                    Y1 = OsaY - pulA;
                    X2 = X1 - 10;
                    Y2 = OsaY + pulA - R( M.FA / 10.0 );
                    TmgCara( "2", X1, Y1, X2, Y2 );
                    X1 = X2;
                    Y1 = Y2;
                    X2 = xx1;
                    Y2 = OsaY + pulA;
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
                if (V( M.FZasek, "PO" ))     // zasek zprava nebo z obou stran
                {
                    X1 = xx2;
                    Y1 = OsaY - pulA;
                    X2 = X1 + 10;
                    Y2 = OsaY - pulA + R( M.FA / 10.0 );
                    TmgCara( "2", X1, Y1, X2, Y2 );
                    X1 = X2;
                    Y1 = Y2;
                    X2 = xx2;
                    Y2 = OsaY + pulA;
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
            }

            // preruseni dlouheho modulu
            if (M.FZkrac)
                Preruseni( xx1 + R( (xx2 - xx1) / 2 ) );

            // kota prumeru
            if (koty)
            {
                X1 = xx1 + Math.Min( XKotaDelta, M.FL - 5 );
                Y1 = OsaY - pulA;
                X2 = X1;
                Y2 = OsaY + pulA;
                if (V( M.FTyp, "QYF" ))     // kvadraty
                    KotaP( Str( XModul( "A" ) ) + "x" + Str( XModul( "B" ) ), znakPrum ? "`" : "", Str( XModul( "A", "C" ) ) + "x" + Str( XModul( "B", "C" ) ) );
                else
                    KotaP( XModul( "A" ), znakPrum ? "`" : "", XModul( "A", "C" ) );
            }

            // delkova kota - kresli se vzdy
            X1 = xx1;                   // leva vynaseci cara
            Y1 = YKota - 5;
            X2 = xx1;
            Y2 = OsaY;
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx2;                   // prava vynaseci cara
            Y1 = YKota - 5;
            X2 = xx2;
            Y2 = OsaY;
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx1;
            Y1 = YKota;
            X2 = xx2;
            Y2 = YKota;
            if (PocetModulu == 1 && !M.FNakovek)     // jen jeden modul - kota je zaroven celkovou
                Kota( Str( XModul( "L" ) ) + " +" + Str( CelkR.FLtp ) + " -" + Str( CelkR.FLtm ), "", "L", XModul( "L", "C" ) );
            else
                Kota( XModul( "L" ), "", M.FOzn, XModul( "L", "C" ) );

            AktX = xx2;     // pro navazujici modul

            // srafovani u nakovku
            if (srafy)
            {
                if (Hod( M.FRez ) == "1")     // rez - krizem
                {
                    Srafy1( xx1, yy1, xx2, yy2, "L" );
                    Srafy1( xx1, yy1, xx2, yy2, "P" );
                }
                else
                    Srafy1( xx1, yy1, xx2, yy2 );
            }

            // derovany zaves
            if (dira)
            {
                double d = Int( Math.Min( (xx2 - xx1) / 3, (yy2 - yy1) / 3 ) );
                X1 = xx1 + Int( (xx2 - xx1) / 2 );
                Y1 = OsaY;
                TmgESrafy( X1, Y1, d, d, 0, 360, "Z" );     // Z = vyplneno bile
                // kruh nadvakrat - uzavreny oblouk je potlacen (stara data z D95)
                TmgEOblouk( X1, Y1, d, d, 0, 180, "1" );
                TmgEOblouk( X1, Y1, d, d, 180, 360, "1" );
            }
        }

        /// <summary> VFP NCanvas.Kuzel - kuzelovy modul (A vlevo, B vpravo) </summary>
        void Kuzel(bool znakPrum = true, bool srafy = false)
        {
            double xx1, xx2, yy1, yy2;
            double pulA = R( M.FA / 2.0 ), pulB = R( M.FB / 2.0 );

            xx1 = AktX;

            // leva svisla cara
            X1 = AktX;
            Y1 = OsaY - pulA;
            yy1 = Y1;
            X2 = X1;
            Y2 = OsaY + pulA;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // prava svisla cara
            X1 = AktX + M.FL;
            Y1 = OsaY - pulB;
            X2 = X1;
            Y2 = OsaY + pulB;
            xx2 = X2;
            yy2 = Y2;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // spodni cara
            X1 = AktX;
            Y1 = OsaY - pulA;
            X2 = X1 + M.FL;
            Y2 = OsaY - M.FB / 2.0;
            TmgCara( "1", X1, Y1, X2, Y2 );

            // horni cara
            X1 = AktX;
            Y1 = OsaY + pulA;
            X2 = X1 + M.FL;
            Y2 = OsaY + M.FB / 2.0;
            TmgCara( "1", X1, Y1, X2, Y2 );

            if (!Hrub)
            {
                if (Hod( M.FZasek ) == "L")     // zasek zleva
                {
                    X1 = xx1;
                    Y1 = OsaY - pulA;
                    X2 = X1 - 10;
                    Y2 = OsaY + pulA - R( M.FA / 10.0 );
                    TmgCara( "2", X1, Y1, X2, Y2 );
                    X1 = X2;
                    Y1 = Y2;
                    X2 = xx1;
                    Y2 = OsaY + pulA;
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
                if (Hod( M.FZasek ) == "P")     // zasek zprava
                {
                    X1 = xx2;
                    Y1 = OsaY - pulB;
                    X2 = X1 + 10;
                    Y2 = OsaY - pulB + R( M.FB / 10.0 );
                    TmgCara( "2", X1, Y1, X2, Y2 );
                    X1 = X2;
                    Y1 = Y2;
                    X2 = xx2;
                    Y2 = OsaY + pulB;
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
            }

            if (M.FZkrac)
                Preruseni( xx1 + R( (xx2 - xx1) / 2 ) );

            // koty prumeru - jen pokud se lisi od sousedniho modulu
            // VFP: u prvniho zaznamu SKIP -1 zustane na nem (BOF) - xxPredchozi vrati FBk tohoto modulu
            if (XxPredchozi() != XModul( "A" ))
            {
                X1 = xx1 + Math.Min( XKotaDeltaKuzel1, M.FL - 5 );
                Y1 = OsaY - pulA;
                X2 = X1;
                Y2 = OsaY + pulA;
                TmgCara( "2", xx1, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx1, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "A" ), znakPrum ? "`" : "", XModul( "A", "C" ) );
            }

            if (XxNasledujici() != XModul( "B" ))
            {
                X1 = xx2 - Math.Min( XKotaDeltaKuzel2, M.FL - 5 );
                Y1 = OsaY - pulB;
                X2 = X1;
                Y2 = OsaY + pulB;
                TmgCara( "2", xx2, Y1, X1 - 5, Y1 );
                TmgCara( "2", xx2, Y2, X1 - 5, Y2 );
                KotaP( XModul( "B" ), znakPrum ? "`" : "", XModul( "B", "C" ) );
            }

            X1 = xx1;           // leva vynaseci cara
            Y1 = YKota - 5;
            X2 = xx1;
            Y2 = OsaY;
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx2;           // prava vynaseci cara
            Y1 = YKota - 5;
            X2 = xx2;
            Y2 = OsaY;
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx1;
            Y1 = YKota;
            X2 = xx2;
            Y2 = YKota;
            Kota( XModul( "L" ), "", M.FOzn, XModul( "L", "C" ) );

            AktX = xx2;

            if (srafy)
                Srafy1( xx1, yy1, xx2, yy2 );
        }

        /// <summary> VFP NCanvas.Kvadrat - obrys jako prumer + uhlopricky </summary>
        void Kvadrat(double zasek = 0, bool srafy = false, bool koty = true)
        {
            double xx1 = AktX;

            Prumer( false, srafy, false );      // obrys - bez znaku prumeru a bez kot prumeru

            // proskrtnuti zleva dole sikmo vpravo nahoru
            X1 = xx1;
            Y1 = OsaY - R( M.FA / 2.0 );
            X2 = X1 + M.FL;
            Y2 = OsaY + R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            // proskrtnuti zleva nahore sikmo vpravo dolu
            X1 = xx1;
            Y1 = OsaY + R( M.FA / 2.0 );
            X2 = X1 + M.FL;
            Y2 = OsaY - R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            AktX = X2;

            if (koty)
            {
                X1 = xx1 + Math.Min( XKotaDelta, M.FL - 5 );
                Y1 = OsaY - R( M.FA / 2.0 );
                X2 = X1;
                Y2 = OsaY + R( M.FA / 2.0 );
                KotaP( Str( XModul( "A" ) ) + "x" + Str( XModul( "B" ) ), "", Str( XModul( "A", "C" ) ) + "x" + Str( XModul( "B", "C" ) ) );
            }
        }

        /// <summary> VFP NCanvas.Pouzdro - pouzdro (dira) v rezu </summary>
        void Pouzdro(string srafy = "3")
        {
            double xx1 = M.FX;
            double xx2 = xx1 + M.FL;
            double yy1 = OsaY - R( M.FA / 2.0 );
            double yy2 = yy1 + M.FA;
            double yy3 = OsaY - R( M.FD / 2.0 );
            double yy4 = yy3 + M.FD;

            TmgSrafy( xx1, yy1, xx2, yy3, srafy );
            TmgSrafy( xx1, yy4, xx2, yy2, srafy );

            TmgCara( "1", xx1, yy1, xx2, yy1 );
            TmgCara( "1", xx1, yy3, xx2, yy3 );
            TmgCara( "1", xx1, yy4, xx2, yy4 );
            TmgCara( "1", xx1, yy2, xx2, yy2 );

            LevyKonec( xx1, yy1, xx2, yy2, srafy );
            PravyKonec( xx1, yy1, xx2, yy2, srafy );

            if (M.FZkrac)
                Preruseni( xx1 + R( (xx2 - xx1) / 2 ) );

            if (!M.FNakovek)
            {
                // kota prumeru - 2x vetsi vzdalenost od kraje modulu
                X1 = xx1 + Math.Min( 2 * XKotaDelta, M.FL - 5 );
                Y1 = OsaY - R( M.FA / 2.0 );
                X2 = X1;
                Y2 = OsaY + R( M.FA / 2.0 );
                KotaP( XModul( "A" ), "`", XModul( "A", "C" ) );
            }

            X1 = xx1;           // leva vynaseci cara
            Y1 = YKota - 5;
            X2 = xx1;
            Y2 = OsaY - R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx2;           // prava vynaseci cara
            Y1 = YKota - 5;
            X2 = xx2;
            Y2 = OsaY - R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx1;
            Y1 = YKota;
            X2 = xx2;
            Y2 = YKota;
            if (PocetModulu == 1 && !M.FNakovek)
                Kota( Str( XModul( "L" ) ) + " +" + Str( CelkR.FLtp ) + " -" + Str( CelkR.FLtm ), "", "L", XModul( "L", "C" ) );
            else
                Kota( XModul( "L" ), "", M.FOzn, XModul( "L", "C" ) );

            // kota diry - je-li to posledni modul
            if (M.FLast)
            {
                X1 = xx2 + 2 * XKotaDelta;
                Y1 = OsaY - M.FD / 2.0;
                X2 = X1;
                Y2 = OsaY + M.FD / 2.0;
                TmgCara( "2", xx2, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx2, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "D" ), "`", XModul( "D", "C" ), true );
            }

            AktX = xx2;
        }

        /// <summary> VFP NCanvas.LevyKonec - levy konec pouzdra </summary>
        void LevyKonec(double xx1, double yy1, double xx2, double yy2, string srafy)
        {
            double nA = yy2 - yy1;
            double tlSteny = (nA - M.FD) / 2;

            if (Hrub)
            {
                if (M.FFirst)
                    TmgCara( "1", xx1, yy1, xx1, yy2 );
                return;
            }

            if (M.FFirst)     // prvni modul zleva
            {
                TmgCara( "1", xx1, OsaY - R( M.FD / 2.0 ), xx1, OsaY + R( M.FD / 2.0 ) );

                double y1 = OsaY + M.FD / 2.0 + (nA - M.FD) / 4;
                TmgESrafy( xx1, y1, tlSteny / 2, tlSteny, 90, 180, srafy );
                TmgEOblouk( xx1, y1, tlSteny / 2, tlSteny, 90, 180, "1" );

                double y2 = OsaY - M.FD / 2.0 - (nA - M.FD) / 4;
                TmgESrafy( xx1, y2, tlSteny / 2, tlSteny, 90, 180, srafy );
                TmgEOblouk( xx1, y2, tlSteny / 2, tlSteny, 90, 180, "1" );

                TmgCara( "1", xx1 - tlSteny / 4, y1, xx1 - tlSteny / 4, y2 );

                TmgCara( "4", xx1, yy1, xx1, yy1 + tlSteny, 3 );
                TmgCara( "4", xx1, yy2 - tlSteny, xx1, yy2, 3 );
            }
            else
            {
                Moduly.Skip( -1 );      // predchazejici modul
                double aPredch = M.FA;
                bool nakovek = M.FNakovek;
                Moduly.Skip( 1 );

                if (aPredch < nA)
                {
                    double delta = (nA - aPredch) / 2;
                    TmgCara( "1", xx1, yy1, xx1, yy1 + delta );
                    TmgCara( "1", xx1, yy2 - delta, xx1, yy2 );
                }
                if (nakovek)     // vedle je nakovek - carkovane
                {
                    TmgCara( "4", xx1, yy1, xx1, yy1 + tlSteny, 3 );
                    TmgCara( "4", xx1, yy2, xx1, yy2 - tlSteny, 3 );
                }
            }
        }

        /// <summary> VFP NCanvas.PravyKonec - pravy konec pouzdra </summary>
        void PravyKonec(double xx1, double yy1, double xx2, double yy2, string srafy)
        {
            double nA = yy2 - yy1;
            double tlSteny = (nA - M.FD) / 2;

            if (Hrub)
            {
                if (M.FLast)
                    TmgCara( "1", xx2, yy1, xx2, yy2 );
                return;
            }

            if (M.FLast)     // posledni modul zprava
            {
                TmgCara( "1", xx2, OsaY - R( M.FD / 2.0 ), xx2, OsaY + R( M.FD / 2.0 ) );

                double y1 = OsaY + R( M.FD / 2.0 ) + R( (nA - M.FD) / 4 );
                TmgESrafy( xx2, y1, tlSteny / 2, tlSteny, 270, 180, srafy );
                TmgEOblouk( xx2, y1, tlSteny / 2, tlSteny, 270, 180, "1" );

                double y2 = OsaY - R( M.FD / 2.0 ) - R( (nA - M.FD) / 4 );
                TmgESrafy( xx2, y2, tlSteny / 2, tlSteny, 270, 180, srafy );
                TmgEOblouk( xx2, y2, tlSteny / 2, tlSteny, 270, 180, "1" );

                TmgCara( "1", xx2 + tlSteny / 4, y1, xx2 + tlSteny / 4, y2 );

                TmgCara( "4", xx2, yy1, xx2, yy1 + tlSteny, 3 );
                TmgCara( "4", xx2, yy2 - tlSteny, xx2, yy2, 3 );
            }
            else
            {
                Moduly.Skip( 1 );       // nasledujici modul
                double aDalsi = M.FA;
                bool nakovek = M.FNakovek;
                Moduly.Skip( -1 );

                if (aDalsi < nA)
                {
                    double delta = R( (nA - aDalsi) / 2 );
                    TmgCara( "1", xx2, yy1, xx2, yy1 + delta );
                    TmgCara( "1", xx2, yy2 - delta, xx2, yy2 );
                }
                if (nakovek)
                {
                    TmgCara( "4", xx2, yy1, xx2, yy1 + tlSteny, 3 );
                    TmgCara( "4", xx2, yy2, xx2, yy2 - tlSteny, 3 );
                }
            }
        }

        /// <summary> VFP NCanvas.KPouzdro1 - kuzelove pouzdro, vetsi prumer vlevo; koty "LP" / "L" / "P" </summary>
        void KPouzdro1(string srafy = "3", string koty = "LP")
        {
            double xx1 = M.FX;
            double xx2 = xx1 + M.FL;
            double yy1 = OsaY - R( M.FA / 2.0 );
            double yy2 = yy1 + M.FA;
            double yy3 = OsaY - R( M.FD / 2.0 );
            double yy4 = yy3 + M.FD;
            double yy5 = OsaY - R( M.FB / 2.0 );
            double yy6 = yy5 + M.FB;

            Tmg3Srafy( xx1, yy1, xx1, yy3, xx2, yy3, srafy );
            Tmg3Srafy( xx1, yy1, xx2, yy3, xx2, yy5, srafy );
            Tmg3Srafy( xx1, yy4, xx1, yy2, xx2, yy4, srafy );
            Tmg3Srafy( xx1, yy2, xx2, yy4, xx2, yy6, srafy );

            TmgCara( "1", xx1, yy1, xx2, yy5 );
            TmgCara( "1", xx1, yy3, xx2, yy3 );
            TmgCara( "1", xx1, yy4, xx2, yy4 );
            TmgCara( "1", xx1, yy2, xx2, yy6 );

            LevyKonec( xx1, yy1, xx2, yy2, srafy );
            PravyKonec( xx1, yy5, xx2, yy6, srafy );

            // koty prumeru
            if (koty.Contains( "P" ))     // prava kota
            {
                X1 = M.FLast ? xx2 + 4 * XKotaDelta : xx2 + 2 * XKotaDelta;
                X2 = X1;
                Y1 = yy5;
                Y2 = yy6;
                TmgCara( "2", xx2, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx2, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "B" ), "`", XModul( "B", "C" ) );
            }
            if (koty.Contains( "L" ))     // leva kota
            {
                X1 = M.FFirst ? xx1 - XKotaDelta : xx1 - 4 * XKotaDelta;
                X2 = X1;
                Y1 = yy1;
                Y2 = yy2;
                TmgCara( "2", xx1, yy1, X1 - 5, Y1 );
                TmgCara( "2", xx1, yy2, X1 - 5, Y2 );
                KotaP( XModul( "A" ), "`", XModul( "A", "C" ) );
            }

            // kota delky
            X1 = xx1;
            Y1 = YKota - 5;
            X2 = xx1;
            Y2 = OsaY - R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx2;
            Y1 = YKota - 5;
            X2 = xx2;
            Y2 = OsaY - R( M.FB / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx1;
            Y1 = YKota;
            X2 = xx2;
            Y2 = YKota;
            Kota( XModul( "L" ), "", M.FOzn, XModul( "L", "C" ) );

            // kota diry - je-li to posledni modul
            if (M.FLast)
            {
                X1 = xx2 + 2 * XKotaDelta;
                Y1 = OsaY - M.FD / 2.0;
                X2 = X1;
                Y2 = OsaY + M.FD / 2.0;
                TmgCara( "2", xx2, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx2, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "D" ), "`", XModul( "D", "C" ) );
            }

            AktX = xx2;
        }

        /// <summary> VFP NCanvas.KPouzdro2 - kuzelove pouzdro, vetsi prumer vpravo </summary>
        void KPouzdro2(string srafy = "3", string koty = "LP")
        {
            double xx1 = M.FX;
            double xx2 = xx1 + M.FL;
            double yy1 = OsaY - R( M.FB / 2.0 );
            double yy2 = yy1 + M.FB;
            double yy3 = OsaY - R( M.FD / 2.0 );
            double yy4 = yy3 + M.FD;
            double yy5 = OsaY - R( M.FA / 2.0 );
            double yy6 = yy5 + M.FA;

            Tmg3Srafy( xx1, yy1, xx1, yy3, xx2, yy3, srafy );
            Tmg3Srafy( xx1, yy1, xx2, yy3, xx2, yy5, srafy );
            Tmg3Srafy( xx1, yy4, xx1, yy2, xx2, yy4, srafy );
            Tmg3Srafy( xx1, yy2, xx2, yy4, xx2, yy6, srafy );

            TmgCara( "1", xx1, yy1, xx2, yy5 );
            TmgCara( "1", xx1, yy3, xx2, yy3 );
            TmgCara( "1", xx1, yy4, xx2, yy4 );
            TmgCara( "1", xx1, yy2, xx2, yy6 );

            LevyKonec( xx1, yy1, xx2, yy2, srafy );
            PravyKonec( xx1, yy5, xx2, yy6, srafy );

            if (koty.Contains( "P" ))
            {
                X1 = M.FLast ? xx2 + 4 * XKotaDelta : xx2 + 2 * XKotaDelta;
                X2 = X1;
                Y1 = yy5;
                Y2 = yy6;
                TmgCara( "2", xx2, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx2, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "A" ), "`", XModul( "A", "C" ) );
            }
            if (koty.Contains( "L" ))
            {
                X1 = xx1 - XKotaDelta;
                X2 = X1;
                Y1 = yy1;
                Y2 = yy2;
                TmgCara( "2", xx1, yy1, X1 - 5, Y1 );
                TmgCara( "2", xx1, yy2, X1 - 5, Y2 );
                KotaP( XModul( "B" ), "`", XModul( "B", "C" ) );
            }

            X1 = xx1;
            Y1 = YKota - 5;
            X2 = xx1;
            Y2 = OsaY - R( M.FB / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx2;
            Y1 = YKota - 5;
            X2 = xx2;
            Y2 = OsaY - R( M.FA / 2.0 );
            TmgCara( "2", X1, Y1, X2, Y2 );

            X1 = xx1;
            Y1 = YKota;
            X2 = xx2;
            Y2 = YKota;
            Kota( XModul( "L" ), "", M.FOzn, XModul( "L", "C" ) );

            if (M.FLast)
            {
                X1 = xx2 + 2 * XKotaDelta;
                Y1 = OsaY - M.FD / 2.0;
                X2 = X1;
                Y2 = OsaY + M.FD / 2.0;
                TmgCara( "2", xx2, Y1, X1 + VynaseciDelta, Y1 );
                TmgCara( "2", xx2, Y2, X1 + VynaseciDelta, Y2 );
                KotaP( XModul( "D" ), "`", XModul( "D", "C" ) );
            }

            AktX = xx2;
        }

        /// <summary> VFP NCanvas.Preruseni - symbol preruseni zkraceneho modulu </summary>
        void Preruseni(double x)
        {
            const double presahY = 15, sesikmeni = 5, xDelta = 2;
            double x1 = X1, x2 = X2, y1 = Y1, y2 = Y2;

            X1 = x - sesikmeni;
            X2 = x + sesikmeni;
            Y1 = OsaY - R( M.FA / 2.0 ) - presahY;
            Y2 = OsaY + R( M.FA / 2.0 ) + presahY;

            TmgFillTriangle( X1 - xDelta, Y1, X1 + 2 * xDelta, Y1, X2 - xDelta, Y2 );
            TmgFillTriangle( X1 + 2 * xDelta, Y1, X2 - xDelta, Y2, X2 + xDelta, Y2 );
            TmgCara( "2", X1 - xDelta, Y1, X2 - xDelta, Y2 );
            TmgCara( "2", X1 + xDelta, Y1, X2 + xDelta, Y2 );

            X1 = x1;
            X2 = x2;
            Y1 = y1;
            Y2 = y2;
        }

        /// <summary>
        /// VFP NCanvas.Srafy1 - srafovani obdelniku carami; smer null = VFP PCOUNT() &lt; 5 - smer se strida (L / P)
        /// <br>VFP: vzdalenost sraf (SrafyVzd) se pri L zmensi a pri P zvetsi o 1 - stav trva i mezi nacrty</br>
        /// </summary>
        void Srafy1(double x1, double y1, double x2, double y2, string smer = null)
        {
            if (smer == null)
            {
                SmerSraf = SmerSraf == "L" ? "P" : "L";
                smer = SmerSraf;
            }

            if (smer == "L")     // sklon sraf doleva
            {
                SrafyVzd -= 1;   // aby srafy na sebe nenavazovaly
                double krok = SrafyVzd;
                for (Y1 = y1; Y1 <= y2; Y1 += krok)
                {
                    X1 = x2;
                    Y2 = y2;
                    X2 = x2 - y2 + Y1;
                    if (X2 < x1)
                    {
                        X2 = x1;
                        Y2 = x2 - x1 + Y1;
                    }
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
                double krokZpet = -SrafyVzd;
                for (X1 = x2; X1 >= x1; X1 += krokZpet)
                {
                    Y1 = y1;
                    X2 = x1;
                    Y2 = y1 - x1 + X1;
                    if (Y2 > y2)
                    {
                        Y2 = y2;
                        X2 = y1 - y2 + X1;
                    }
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
            }
            else     // sklon sraf doprava
            {
                SrafyVzd += 1;
                double krok = SrafyVzd;
                for (Y1 = y1; Y1 <= y2; Y1 += krok)
                {
                    X1 = x1;
                    Y2 = y2;
                    X2 = x1 + y2 - Y1;
                    if (X2 > x2)
                    {
                        X2 = x2;
                        Y2 = x2 - x1 + Y1;
                    }
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
                for (X1 = x1; X1 <= x2; X1 += krok)
                {
                    Y1 = y1;
                    X2 = x2;
                    Y2 = y1 + x2 - X1;
                    if (Y2 > y2)
                    {
                        Y2 = y2;
                        X2 = y2 - y1 + X1;
                    }
                    TmgCara( "2", X1, Y1, X2, Y2 );
                }
            }
        }

        #endregion

        #region <<< Moduly se svislou osou >>>

        /// <summary> VFP NCanvas.Kotouc - typ O okovany (rovny okraj), N neokovany (zaobleny); srafy 5 = nakovek </summary>
        void Kotouc(string typ, string srafy = " ")
        {
            // VFP: koeficient se jednou nastavi na 0.8 a uz se nevraci (plati i pro dalsi kotouce a nacrty)
            if (typ != "O")
                KotoucKoef = 0.8;

            double xx1 = OsaX - KotoucKoef * M.FA / 2;
            double xx2 = OsaX + KotoucKoef * M.FA / 2;
            double yy1 = AktY;
            double yy2 = yy1 + M.FL;

            if (typ == "O")
            {
                if (!Prazdne( srafy ))
                    TmgSrafy( xx1, yy1, xx2, yy2, srafy );
                TmgCara( "1", xx1, yy1, xx1, yy2 );     // leva
                TmgCara( "1", xx2, yy1, xx2, yy2 );     // prava
                TmgCara( "1", xx1, yy1, xx2, yy1 );     // spodni
                TmgCara( "1", xx1, yy2, xx2, yy2 );     // horni
            }
            else
            {
                if (!Prazdne( srafy ))
                    TmgSrafy( xx1, yy1, xx2, yy2, srafy );

                double celkL = 0;    // VFP nCelkL
                if (XxJeden( ref celkL ))     // modul se svym prumerem je jen jeden
                {
                    // levy okraj
                    if (!Prazdne( srafy ))
                        TmgESrafy( xx1, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 90, 180, srafy );
                    TmgEOblouk( xx1, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 90, 180, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    // pravy okraj
                    if (!Prazdne( srafy ))
                        TmgESrafy( xx2, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 270, 180, srafy );
                    TmgEOblouk( xx2, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 270, 180, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );

                    TmgCara( "1", xx1, yy1, xx2, yy1 );     // spodni
                    TmgCara( "1", xx1, yy2, xx2, yy2 );     // horni
                }
                else if (M.FLast)     // posledni modul - zaobleni zatoceno dovnitr
                {
                    if (!Prazdne( srafy ))
                        TmgESrafy( xx1, yy1, celkL / 2, 2.0 * M.FL, 180, 90, srafy );
                    TmgEOblouk( xx1, yy1, celkL / 2, 2.0 * M.FL, 180, 90, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    if (!Prazdne( srafy ))
                        TmgESrafy( xx2, yy1, celkL / 2, 2.0 * M.FL, 270, 90, srafy );
                    TmgEOblouk( xx2, yy1, celkL / 2, 2.0 * M.FL, 270, 90, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );

                    TmgCara( "1", xx1, yy2, xx2, yy2 );     // horni
                }
                else if (M.FFirst || XxDalsiJeOkovany())     // prvni neokovany modul - zaobleni se rozevira
                {
                    if (!Prazdne( srafy ))
                        TmgESrafy( xx1, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 90, 90, srafy );
                    TmgEOblouk( xx1, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 90, 90, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    if (!Prazdne( srafy ))
                        TmgESrafy( xx2, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 0, 90, srafy );
                    TmgEOblouk( xx2, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 0, 90, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );

                    TmgCara( "1", xx1, yy1, xx2, yy1 );     // spodni
                    TmgCara( "4", xx1 - celkL / 4, yy2, xx2 + celkL / 4, yy2 );     // horni carkovana - dalsi modul je nakovek
                    Pom = celkL / 4;
                }
                else     // modul uvnitr - bocni cara rovna (VFP: Pom z drivejsiho modulu)
                {
                    TmgCara( "1", xx1 - Pom, yy1, xx1 - Pom, yy2 );
                    TmgCara( "4", xx1, yy1, xx1, yy2 );
                    TmgCara( "1", xx2 + Pom, yy1, xx2 + Pom, yy2 );
                    TmgCara( "4", xx2, yy1, xx2, yy2 );
                }
            }

            // kota prumeru (ne pro nakovek)
            if (!M.FNakovek)
            {
                X1 = OsaX - KotoucKoef * M.FA / 2;
                X2 = OsaX + KotoucKoef * M.FA / 2;
                if (PocetModulu > 1 && M.FLast)     // kota nahoru nad vykovek
                {
                    YKotaPrum = yy2 + YKotaDeltaH;
                    Y1 = yy2 + YKotaDeltaS / 2;
                    Y2 = Y1;
                    TmgCara( "2", X1, yy2, X1, Y1 + VynaseciDelta );
                    TmgCara( "2", X2, yy2, X2, Y1 + VynaseciDelta );
                }
                else     // kota dolu pod vykovek
                {
                    YKotaPrum = YKotaPrum - YKotaDeltaS;
                    Y1 = YKotaPrum;
                    Y2 = Y1;
                    TmgCara( "2", X1, yy1, X1, Y1 - 5 );
                    TmgCara( "2", X2, yy1, X2, Y1 - 5 );
                }
                // ZDAS - oznaceni misto cisteho rozmeru, bez toleranci
                if (Ciste)
                    KotaV( "`" + XcModul( "FAK" ), "`" + XcModul( "FAC" ), "", "" );
                else
                    KotaV( "`" + XcModul( "FAK" ), M.FOzn.Trim(), "", "" );
            }

            // kota vysky
            X1 = OsaX + M.FA / 2.0 + 2 * XKotaDelta;
            Y1 = yy1;
            X2 = X1;
            Y2 = yy2;
            xx1 = X1;

            if (M.FNakovek)
                KotaS( XcModul( "FLK" ), M.FOzn.Trim(), "", "" );
            else if (PocetModulu > 1 || VitModulu() > 1)
            {
                if (Ciste)
                    KotaS( Str( M.FLk ), Str( M.FLc ), Str( M.FLtp ), Str( M.FLtm ) );
                else
                    KotaS( XcModul( "FLK" ), M.FOzn.Trim(), "", "" );
            }
            else     // jen jeden modul - rozmery z celkovych rozmeru
            {
                if (Ciste)
                    KotaS( Str( CelkR.FLk ), Str( CelkR.FLc ), Str( CelkR.FLtp ), Str( CelkR.FLtm ) );
                else
                    KotaS( Str( CelkR.FLk ), M.FOzn.Trim(), "", "" );
            }

            TmgCara( "2", xx2, yy1, xx1 + VynaseciDelta, yy1 );     // spodni vynaseci cara
            TmgCara( "2", xx2, yy2, xx1 + VynaseciDelta, yy2 );     // horni vynaseci cara

            AktY = yy2;     // pro navazujici modul
        }

        /// <summary> VFP NCanvas.Krouzek - typ O okovany, N neokovany; srafy 5 = nakovek </summary>
        void Krouzek(string typ, string srafy = "3")
        {
            double xx1 = OsaX - M.FA / 2.0;
            double xx2 = OsaX + M.FA / 2.0;
            double yy1 = AktY;
            double yy2 = yy1 + M.FL;
            double tlSteny = (M.FA - M.FD) / 2.0;

            // srafovani
            TmgSrafy( xx1, yy1, xx1 + tlSteny, yy2, srafy );
            TmgSrafy( xx2 - tlSteny, yy1, xx2, yy2, srafy );

            SpodniKonec( xx1, yy1, xx2, yy2 );
            HorniKonec( xx1, yy1, xx2, yy2 );

            // dira
            TmgCara( "1", xx1 + tlSteny, yy1, xx1 + tlSteny, yy2 );
            TmgCara( "1", xx2 - tlSteny, yy1, xx2 - tlSteny, yy2 );

            if (typ == "O")
            {
                TmgCara( "1", xx1, yy1, xx1, yy2 );
                TmgCara( "1", xx2, yy1, xx2, yy2 );
            }
            else
            {
                double celkL = 0;
                if (XxJeden( ref celkL ))
                {
                    TmgESrafy( xx1, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 90, 180, srafy );
                    TmgEOblouk( xx1, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 90, 180, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    TmgESrafy( xx2, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 270, 180, srafy );
                    TmgEOblouk( xx2, yy1 + M.FL / 2.0, M.FL / 2.0, M.FL, 270, 180, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );
                }
                else if (M.FLast)     // posledni modul - zaobleni zatoceno dovnitr
                {
                    TmgESrafy( xx1, yy1, celkL / 2, 2.0 * M.FL, 180, 90, srafy );
                    TmgEOblouk( xx1, yy1, celkL / 2, 2.0 * M.FL, 180, 90, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    TmgESrafy( xx2, yy1, celkL / 2, 2.0 * M.FL, 270, 90, srafy );
                    TmgEOblouk( xx2, yy1, celkL / 2, 2.0 * M.FL, 270, 90, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );
                }
                else     // zaobleni se rozevira
                {
                    TmgESrafy( xx1, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 90, 90, srafy );
                    TmgEOblouk( xx1, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 90, 90, "1" );
                    TmgCara( "4", xx1, yy1, xx1, yy2, 3 );

                    TmgESrafy( xx2, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 0, 90, srafy );
                    TmgEOblouk( xx2, yy1 + M.FL, celkL / 2, 2.0 * M.FL, 0, 90, "1" );
                    TmgCara( "4", xx2, yy1, xx2, yy2, 3 );
                }
            }

            // kota diry - jen u prvniho modulu (nakovek nema cisty rozmer - hleda se prvni ne-nakovek)
            if (M.FFirst)
            {
                int rec = Moduly.Recno;
                while (M.FNakovek)
                    Moduly.Skip( 1 );
                if (XModul( "D" ) > 0)
                {
                    X1 = OsaX - M.FD / 2.0;
                    X2 = OsaX + M.FD / 2.0;
                    YKotaPrum = yy1 - YKotaDeltaS;
                    Y1 = YKotaPrum;
                    Y2 = Y1;
                    TmgCara( "2", X1, yy1, X1, Y1 - 5 );
                    TmgCara( "2", X2, yy1, X2, Y1 - 5 );
                    if (Ciste)
                        KotaV( "`" + XcModul( "FDK" ), "`" + XcModul( "FDC" ), "", "" );
                    else
                        KotaV( "`" + XcModul( "FDK" ), "Da", "", "" );
                }
                Moduly.Goto( rec );
            }

            // kota prumeru (ne pro nakovek)
            if (!M.FNakovek)
            {
                X1 = OsaX - M.FA / 2.0;
                X2 = OsaX + M.FA / 2.0;
                if (PocetModulu > 1 && M.FLast)     // nahoru nad vykovek
                {
                    YKotaPrum = yy2 + YKotaDeltaH;
                    Y1 = yy2 + YKotaDeltaH;
                    Y2 = Y1;
                    TmgCara( "2", X1, yy2, X1, Y1 + VynaseciDelta );
                    TmgCara( "2", X2, yy2, X2, Y1 + VynaseciDelta );
                }
                else     // dolu pod vykovek
                {
                    YKotaPrum = YKotaPrum - YKotaDeltaS;
                    Y1 = YKotaPrum;
                    Y2 = Y1;
                    TmgCara( "2", X1, yy1, X1, Y1 - 5 );
                    TmgCara( "2", X2, yy1, X2, Y1 - 5 );
                }
                if (Ciste)
                    KotaV( "`" + XcModul( "FAK" ), "`" + XcModul( "FAC" ), "", "" );
                else
                    KotaV( "`" + XcModul( "FAK" ), M.FOzn.Trim(), "", "" );
            }

            // kota vysky
            X1 = OsaX + AMax / 2 + 2 * XKotaDelta;
            Y1 = yy1;
            X2 = X1;
            Y2 = yy2;

            TmgCara( "2", xx2, yy1, X1 + VynaseciDelta, yy1 );     // spodni vynaseci cara
            TmgCara( "2", xx2, yy2, X1 + VynaseciDelta, yy2 );     // horni vynaseci cara

            if (M.FNakovek)
                KotaS( XcModul( "FLK" ), M.FOzn.Trim(), "", "" );
            else if (PocetModulu > 1)
            {
                if (Ciste)
                    KotaS( XcModul( "FLK" ), XcModul( "FLC" ), "", "" );
                else
                    KotaS( XcModul( "FLK" ), M.FOzn.Trim(), "", "" );
            }
            else
            {
                if (Ciste)
                    KotaS( Str( CelkR.FLk ), Str( CelkR.FLc ), "", "" );
                else
                    KotaS( Str( CelkR.FLk ), "H", "", "" );
            }

            AktY = yy2;
        }

        /// <summary> VFP NCanvas.MistniZk - mistni zkousky (max. 2, nahore vpravo a vlevo) </summary>
        void MistniZk()
        {
            ModulyKurzor k = Moduly;
            int pocetMz = k.Vse.Count( m => m.FNakovek && Hod( m.FTypNak ) == "M" );
            if (pocetMz <= 0)
                return;

            // prvni kresleny modul, ne nakovek (LOCATE v aktivnim poradi)
            k.GoTop();
            while (!k.Eof && !(M.FKresli && !M.FNakovek))
                k.Skip( 1 );
            if (k.Eof)
                return;

            double koef = V( M.FTyp, "df" ) ? 0.8 : 1;     // neokovane (vyboulene) moduly
            // VFP nDtX / nDtY se pocitaji, ale nepouzivaji

            double xx1 = 0, xx2 = 0;
            double yy1 = AktY;
            double yy2 = yy1 + 20;     // pevna vyska 20
            k.GoBottom();
            // VFP: FA a barva z posledniho zaznamu v aktivnim poradi
            for (int i = 1; i <= pocetMz; i++)
            {
                if (i > 2)     // max. 2 mistni zkousky
                    break;
                if (i == 1)     // vpravo nahore
                {
                    xx2 = OsaX + koef * M.FA / 2;
                    xx1 = xx2 - 40;
                }
                if (i == 2)     // vlevo nahore
                {
                    xx1 = OsaX - koef * M.FA / 2;
                    xx2 = xx1 + 40;
                }
                MiZk( xx1, yy1, xx2, yy2 );
            }
        }

        /// <summary> VFP NCanvas.MiZk </summary>
        void MiZk(double xx1, double yy1, double xx2, double yy2)
        {
            TmgSrafy( xx1, yy1, xx2, yy2, "5" );
            TmgCara( "1", xx1, yy1, xx1, yy2 );
            TmgCara( "1", xx2, yy1, xx2, yy2 );
            TmgCara( "1", xx1, yy1, xx2, yy1 );
            TmgCara( "1", xx1, yy2, xx2, yy2 );
        }

        /// <summary> VFP NCanvas.SpodniKonec - spodni hrana krouzku </summary>
        void SpodniKonec(double xx1, double yy1, double xx2, double yy2)
        {
            double tlSteny = (M.FA - M.FD) / 2.0;
            if (M.FFirst)     // prvni modul zespodu
            {
                TmgCara( "1", xx1, yy1, xx2, yy1 );
                return;
            }
            Moduly.Skip( -1 );
            double nA = M.FA;
            bool nakovek = M.FNakovek;
            Moduly.Skip( 1 );

            if (nA < M.FA)
            {
                double delta = (M.FA - nA) / 2;
                TmgCara( "1", xx1, yy1, xx1 + delta, yy1 );
                TmgCara( "1", xx2, yy1, xx2 - delta, yy1 );
            }
            if (nakovek)
            {
                TmgCara( "4", xx1, yy1, xx1 + tlSteny, yy1, 3 );
                TmgCara( "4", xx2, yy1, xx2 - tlSteny, yy1, 3 );
            }
        }

        /// <summary> VFP NCanvas.HorniKonec - horni hrana krouzku </summary>
        void HorniKonec(double xx1, double yy1, double xx2, double yy2)
        {
            double tlSteny = (M.FA - M.FD) / 2.0;
            if (M.FLast)     // posledni modul nahore
            {
                TmgCara( "1", xx1, yy2, xx2, yy2 );
                return;
            }
            Moduly.Skip( 1 );
            double nA = M.FA;
            bool nakovek = M.FNakovek;
            Moduly.Skip( -1 );

            if (nA < M.FA)
            {
                double delta = (M.FA - nA) / 2;
                TmgCara( "1", xx1, yy2, xx1 + delta, yy2 );
                TmgCara( "1", xx2, yy2, xx2 - delta, yy2 );
            }
            if (nakovek)
            {
                TmgCara( "4", xx1, yy2, xx1 + tlSteny, yy2, 3 );
                TmgCara( "4", xx2, yy2, xx2 - tlSteny, yy2, 3 );
            }
        }

        #endregion

        #region <<< Sousedni moduly (VFP xxJeden, xxOkovany, xxPredchozi ...) >>>

        /// <summary> VFP xxJeden - je modul se svym prumerem jen jeden? celkL = delka modulu (+ sousedu se stejnym prumerem) </summary>
        bool XxJeden(ref double celkL)
        {
            double nA = M.FAk;
            bool ret = true;
            int rec = Moduly.Recno;
            celkL = M.FL;

            if (M.FFirst && M.FLast)
                ret = true;
            else if (M.FFirst)
            {
                Moduly.Skip( 1 );
                if (M.FAk == nA)
                {
                    ret = false;
                    celkL += M.FL;
                }
            }
            else if (M.FLast)
            {
                Moduly.Skip( -1 );
                if (M.FAk == nA)
                {
                    ret = false;
                    celkL += M.FL;
                }
            }
            else
            {
                Moduly.Skip( 1 );
                if (M.FAk == nA)
                {
                    ret = false;
                    celkL += M.FL;
                }
                Moduly.Goto( rec );
                Moduly.Skip( -1 );
                if (M.FAk == nA)
                {
                    ret = false;
                    celkL += M.FL;
                }
            }
            Moduly.Goto( rec );
            return ret;
        }

        /// <summary> VFP xxOkovany - je sousedni modul (prvni / posledni) okovany? </summary>
        bool XxOkovany()
        {
            bool ret = true;
            int rec = Moduly.Recno;
            if (M.FFirst)
            {
                Moduly.Skip( 1 );
                if (V( M.FTyp, "df" ))     // neokovane (vyboulene) moduly
                    ret = false;
            }
            else if (M.FLast)
            {
                Moduly.Skip( -1 );
                if (V( M.FTyp, "df" ))
                    ret = false;
            }
            Moduly.Goto( rec );
            return ret;
        }

        /// <summary> VFP xxDalsiJeOkovany </summary>
        bool XxDalsiJeOkovany()
        {
            int rec = Moduly.Recno;
            Moduly.Skip( 1 );
            bool ret = !V( M.FTyp, "df" );
            Moduly.Goto( rec );
            return ret;
        }

        /// <summary> VFP xxPredchozi - prumer predchoziho modulu (D: FAk, kuzel: FBk), jinak 0 </summary>
        double XxPredchozi()
        {
            double ret = 0;
            int rec = Moduly.Recno;
            Moduly.Skip( -1 );
            string typ = Hod( M.FTyp );
            if (typ == "D")
                ret = M.FAk;
            if (typ == ">")
                ret = M.FBk;
            if (typ == "<")
                ret = M.FBk;
            Moduly.Goto( rec );
            return ret;
        }

        /// <summary> VFP xxNasledujici - prumer nasledujiciho modulu (D i kuzel: FAk), jinak 0 </summary>
        double XxNasledujici()
        {
            double ret = 0;
            int rec = Moduly.Recno;
            Moduly.Skip( 1 );
            string typ = Hod( M.FTyp );
            if (typ == "D" || typ == ">" || typ == "<")
                ret = M.FAk;
            Moduly.Goto( rec );
            return ret;
        }

        #endregion

        #region <<< Koty >>>

        /// <summary> VFP NCanvas.SipkaKoty - L vlevo, P vpravo, N nahoru, D dolu (z bodu X1, Y1) </summary>
        void SipkaKoty(string smer)
        {
            switch (smer)
            {
                case "L": X2 = X1 + Sipka1; Y2 = Y1 + Sipka2; break;
                case "P": X2 = X1 - Sipka1; Y2 = Y1 - Sipka2; break;
                case "N": X2 = X1 + Sipka2; Y2 = Y1 - Sipka1; break;
                case "D": X2 = X1 - Sipka2; Y2 = Y1 + Sipka1; break;
            }
            TmgCara( "S", X1, Y1, X2, Y2 );
            switch (smer)
            {
                case "L": X2 = X1 + Sipka1; Y2 = Y1 - Sipka2; break;
                case "P": X2 = X1 - Sipka1; Y2 = Y1 + Sipka2; break;
                case "N": X2 = X1 - Sipka2; Y2 = Y1 - Sipka1; break;
                case "D": X2 = X1 + Sipka2; Y2 = Y1 + Sipka1; break;
            }
            TmgCara( "S", X1, Y1, X2, Y2 );
        }

        /// <summary> VFP: cislo -> TRIMSTR, text -> ALLTRIM </summary>
        static string TextHodnoty(object hodnota)
        {
            switch (hodnota)
            {
                case null: return "";
                case string s: return s.Trim();
                case double d: return Str( d );
                case int n: return Str( n );
                default: return Str( Convert.ToDouble( hodnota ) );
            }
        }

        /// <summary> VFP: cisty rozmer k textu koty - cislo 0 = bez textu </summary>
        static string TextCisty(string znak, object cisty)
        {
            switch (cisty)
            {
                case null: return znak;
                case string s: return znak + s.Trim();
                default:
                    double d = Convert.ToDouble( cisty );
                    return d == 0 ? "" : znak + Str( d );
            }
        }

        /// <summary> VFP NCanvas.Kota s 1 parametrem (celkova kota) </summary>
        void Kota(object kota) => Kota( 1, kota, "", "", "" );

        /// <summary> VFP NCanvas.Kota se 4 parametry (kota, znak, oznaceni, cisty rozmer) </summary>
        void Kota(object kota, string znak, string ozn, object cisty) => Kota( 4, kota, znak, ozn, cisty );

        /// <summary> VFP NCanvas.Kota (ZDAS - bez toleranci) - vodorovna nebo svisla kota z bodu X1,Y1 do X2,Y2 </summary>
        void Kota(int pocet, object kota, string znak, string ozn, object cisty)
        {
            double xx1 = X1, yy1 = Y1, xx2 = X2, yy2 = Y2;
            string text = "", textC = "";
            if (pocet == 1)
                ozn = "";
            else
            {
                text = znak;
                textC = TextCisty( znak, cisty );
            }
            text += TextHodnoty( kota );

            int vyska = VyskaTextu( 14 );
            int delka = DelkaTextu( text, 14 );

            TmgCara( "2", X1, Y1, X2, Y2 );
            if (yy1 == yy2)     // vodorovna kota
            {
                SipkaKoty( "L" );
                X1 = xx2;
                Y1 = yy2;
                SipkaKoty( "P" );

                X1 = xx1 + (xx2 - xx1) / 2 - delka / 2.0;
                Y1 = yy1 + 3;     // mala korekce umisteni koty
                TmgText( X1, Y1, text, "4" );

                int vyskaCist = VyskaTextu( 12, true );     // jen nad vodici linkou textu
                if (Ciste)
                {
                    if (!Prazdne( textC ))
                        TmgText( X1, yy1 - vyskaCist - 3, textC, "3" );     // 3 pixely pod linkou koty
                }
                else if (!Prazdne( ozn ))
                    TmgTextV( X1, yy1 - vyskaCist - 3, ozn, "3" );
            }
            else if (xx1 == xx2)     // svisla kota
            {
                SipkaKoty( "D" );
                X1 = xx2;
                Y1 = yy2;
                SipkaKoty( "N" );

                // prictu delku textu - osa Y je ve Windows opacne
                double y = yy1 + (yy2 - yy1) / 2 - delka / 2.0 + delka;
                TmgText( xx1 - vyska - 1, y, text, "4", true );
                if (Ciste)
                {
                    if (!Prazdne( textC ))
                        TmgText( xx1 + vyska - 20, y, textC, "3", true );
                }
                else if (!Prazdne( ozn ))
                    TmgText( xx1 + vyska - 5, y, ozn, "3", true );
            }
        }

        /// <summary> VFP NCanvas.KotaV - vodorovna kota (ZDAS bez toleranci); cisty = cisty rozmer nebo oznaceni pod kotou </summary>
        void KotaV(string text, string cisty, string tp, string tm)
        {
            double xx1 = X1, yy1 = Y1, xx2 = X2, yy2 = Y2;
            int delka = DelkaTextu( text, 14 );

            TmgCara( "2", X1, Y1, X2, Y2 );
            SipkaKoty( "L" );
            X1 = xx2;
            Y1 = yy2;
            SipkaKoty( "P" );

            X1 = xx1 + (xx2 - xx1) / 2 - delka / 2.0;
            Y1 = yy1 + 3;
            TmgText( X1, Y1, text, "4" );

            int vyskaCist = VyskaTextu( 12, true );
            if (!Prazdne( cisty ))
                TmgText( X1, yy1 - vyskaCist - 3, cisty, "3" );
        }

        /// <summary> VFP NCanvas.KotaS - svisla kota (ZDAS bez toleranci) </summary>
        void KotaS(string text, string cisty, string tp, string tm)
        {
            double xx1 = X1, yy1 = Y1, xx2 = X2, yy2 = Y2;
            int vyska = VyskaTextu( 14 );
            int delka = DelkaTextu( text, 14 );
            int vyskaNad = VyskaTextu( 14, true );
            cisty = (cisty ?? "").Trim();
            int vyskaCisty = VyskaTextu( 12 );
            int delkaCisty = DelkaTextu( cisty, 12 );

            TmgCara( "2", X1, Y1, X2, Y2 );
            SipkaKoty( "D" );
            X1 = xx2;
            Y1 = yy2;
            SipkaKoty( "N" );

            X1 = xx1 + (vyska - vyskaNad) - 1;     // (VFP nejdriv X1 = xx2 - vyska + 4, pak prepsano)
            Y1 = yy1 + (yy2 - yy1) / 2 - delka / 2.0;
            TmgTextS( X1, Y1, text, "4" );

            if (!Prazdne( cisty ))
                TmgText( xx1 + vyskaCisty - 12, Y1 + delkaCisty, cisty, "3", true );
        }

        /// <summary> VFP NCanvas.KotaP - kota prumeru (ZDAS bez toleranci); vsechna volani maji 3 nebo 4 parametry </summary>
        void KotaP(object kota, string znak, object cisty, bool dira = false)
        {
            double xx1 = X1, yy1 = Y1, xx2 = X2, yy2 = Y2;
            string text = znak + TextHodnoty( kota );
            string textC = TextCisty( znak, cisty );

            int vyska = VyskaTextu( 14 );
            int vyskaNad = VyskaTextu( 14, true );
            int delka = DelkaTextu( text, 14 );

            TmgCara( "2", X1, Y1, X2, Y2 );
            if (yy1 == yy2)     // vodorovna kota - VFP: zatim nenastava
            {
                SipkaKoty( "L" );
                X1 = xx2;
                Y1 = yy2;
                SipkaKoty( "P" );

                X1 = xx1 + (xx2 - xx1) / 2 - delka / 2.0;
                Y1 = yy1;
                TmgText( X1, Y1, text );
                if (Ciste && !Prazdne( textC ))
                    TmgText( X1, Y1 - vyska - 3, textC, "3" );
            }
            else if (xx1 == xx2)     // svisla kota
            {
                SipkaKoty( "D" );
                X1 = xx2;
                Y1 = yy2;
                SipkaKoty( "N" );

                X1 = xx1 + (vyska - vyskaNad) - 1;
                Y1 = yy1 + (yy2 - yy1) / 2 - delka / 2.0;
                TmgTextS( X1, Y1, text, "4" );

                if (Ciste)
                {
                    int vyskaCisty = VyskaTextu( 12 );
                    if (!Prazdne( textC ))
                        TmgText( xx1 + vyskaCisty - 12, Y1, textC, "3", true );
                }
            }
        }

        #endregion
    }

    /// <summary>
    /// VFP cursor Moduly: zaznamy v poradi vlozeni (RECNO), aktivni index FSort / FSortDesc a ukazatel zaznamu
    /// <br>SKIP za posledni zaznam = EOF s prazdnym zaznamem; SKIP -1 z prvniho = BOF a ukazatel zustane na prvnim</br>
    /// </summary>
    internal sealed class ModulyKurzor
    {
        readonly List<Modul> radky;
        int[] poradi;
        int pozice;
        bool bof;

        public ModulyKurzor(IList<Modul> moduly)
        {
            radky = moduly.ToList();
            NastavPoradi( false );
            GoTop();
        }

        /// <summary> VFP RECCOUNT() </summary>
        public int Pocet => radky.Count;
        /// <summary> vsechny zaznamy bez ohledu na ukazatel (SQL dotazy) </summary>
        public IEnumerable<Modul> Vse => radky;
        public bool Eof => pozice >= radky.Count;
        public bool Bof => bof || radky.Count == 0;
        /// <summary> VFP RECNO() - na EOF RECCOUNT() + 1 </summary>
        public int Recno => Eof ? radky.Count + 1 : poradi[ pozice ] + 1;
        /// <summary> aktualni zaznam; na EOF novy prazdny (zapis do nej se ztrati - VFP REPLACE na EOF nic nezmeni) </summary>
        public Modul M => Eof ? new Modul() : radky[ poradi[ pozice ] ];

        /// <summary> VFP SET ORDER TO FSort / FSortDesc - ukazatel zustava na zaznamu </summary>
        public void NastavPoradi(bool sestupne)
        {
            int rec = Eof || poradi == null ? 0 : Recno;
            var vzestupne = Enumerable.Range( 0, radky.Count )
                .OrderBy( i => (radky[ i ].FSort ?? "").PadRight( 3 ), StringComparer.Ordinal )
                .ThenBy( i => i )
                .ToList();
            if (sestupne)
                vzestupne.Reverse();
            poradi = vzestupne.ToArray();
            pozice = rec > 0 ? Array.IndexOf( poradi, rec - 1 ) : radky.Count;
            bof = false;
        }

        public void GoTop()
        {
            pozice = 0;
            bof = false;
        }

        public void GoBottom()
        {
            pozice = radky.Count == 0 ? 0 : radky.Count - 1;
            bof = false;
        }

        /// <summary> VFP GOTO n; mimo rozsah = EOF </summary>
        public void Goto(int recno)
        {
            bof = false;
            if (recno < 1 || recno > radky.Count)
            {
                pozice = radky.Count;
                return;
            }
            pozice = Array.IndexOf( poradi, recno - 1 );
        }

        /// <summary> VFP SKIP n (VFP chyby SKIP na EOF / BOF se ignoruji) </summary>
        public void Skip(int n = 1)
        {
            if (n > 0)
            {
                if (Eof)
                    return;
                pozice = Math.Min( pozice + n, radky.Count );
                bof = false;
            }
            else if (n < 0)
            {
                if (bof)
                    return;
                int cil = pozice + n;
                if (cil < 0)
                {
                    pozice = 0;
                    bof = true;
                }
                else
                {
                    pozice = cil;
                    bof = false;
                }
            }
        }
    }
}
