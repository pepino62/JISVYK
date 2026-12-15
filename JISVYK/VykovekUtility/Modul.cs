using System;

namespace JISVYK.VykovekUtility
{
    /// <summary>
    /// modul / nakovek vykovku - VFP cursor tmv (= cursor Moduly libgnacrt ModulyEmpty + sloupce VME19_01TMV)
    /// <br>kreslene rozmery FA / FB / FL / FD / FX pocita az nacrt (VFP NCanvas.Uprava / Prepocet) - jsou to pixely;
    /// cisty (c) a kovany (k) rozmer a tolerance (tp / tm) jsou v mm</br>
    /// <br>VFP sloupce N(5) / N(3) zaokrouhluji pri zapisu na cela cisla - viz <see cref="Vfp.N"/></br>
    /// </summary>
    public class Modul
    {
        // --- VFP cursor Moduly (libgnacrt ModulyEmpty) ---
        public string FModul { get; set; } = "";
        /// <summary> osa vykovku: V vodorovna, S svisla (DDF.FDF08) </summary>
        public string FOsa { get; set; } = "";
        public string FRozmerD { get; set; } = "";
        public string FRozmerL { get; set; } = "";
        public string FRozmerDa { get; set; } = "";
        public string FRozmerD1 { get; set; } = "";
        /// <summary> nazev nakovku (typ + mnozstvi + jednotka, VME19_READ01 cnak) </summary>
        public string FNazev { get; set; } = "";
        public bool FVyska { get; set; }
        public bool FMatrice { get; set; }
        /// <summary> typ modulu pro kresleni (DDK.FDK03): D prumer, Q kvadrat, N/Y/E/F nakovky, &gt; &lt; kuzel, a-k pouzdra/kotouce/krouzky ... </summary>
        public string FTyp { get; set; } = "";

        public int FA { get; set; }
        public int FAc { get; set; }
        public int FAk { get; set; }
        public double FAtp { get; set; }
        public double FAtm { get; set; }

        public int FB { get; set; }
        public int FBc { get; set; }
        public int FBk { get; set; }
        public double FBtp { get; set; }
        public double FBtm { get; set; }

        public int FL { get; set; }
        public int FLc { get; set; }
        public int FLk { get; set; }
        public double FLtp { get; set; }
        public double FLtm { get; set; }

        public int FD { get; set; }
        public int FDc { get; set; }
        public int FDk { get; set; }
        public double FDtp { get; set; }
        public double FDtm { get; set; }

        /// <summary> leva X souradnice modulu v pixelech (vodorovna osa) </summary>
        public int FX { get; set; }
        /// <summary> modul je pro kresleni zkracen (preruseni) </summary>
        public bool FZkrac { get; set; }
        /// <summary> zasek: L zleva, P zprava, O z obou stran (VME19_A_MODULY - jen podelne fdf01 = 01) </summary>
        public string FZasek { get; set; } = "";
        public bool FNakovek { get; set; }
        /// <summary> typ nakovku (DDL.FDL02, ciselnik TA1 VYK_NAKOVKY) </summary>
        public string FTypNak { get; set; } = "";
        /// <summary> modul se kresli (VME19_A_MODULY: ne u rucniho tvaru 90 a u nakovku O/K/M) </summary>
        public bool FKresli { get; set; }
        public string FNak1 { get; set; } = "";
        public int FNak2 { get; set; }
        public string FNak3 { get; set; } = "";
        public string FNak1DA2 { get; set; } = "";
        public string FNak3DA2 { get; set; } = "";
        public int FNakHm { get; set; }
        /// <summary> poradi modulu "001", "002" ... </summary>
        public string FSort { get; set; } = "";
        /// <summary> prvni kresleny modul v poradi kresleni (NCanvas.DataPrepV) </summary>
        public bool FFirst { get; set; }
        /// <summary> posledni kresleny modul v poradi kresleni </summary>
        public bool FLast { get; set; }
        /// <summary> oznaceni modulu na nacrtu (D1, D2, Q1, N1 ... - NCanvas.Uprava) </summary>
        public string FOzn { get; set; } = "";
        /// <summary> barva kresleni modulu: 0 cerna, 1 cervena, 2 modra, 3 zelena, 4 fialova (zvyrazneni noveho / vybraneho modulu) </summary>
        public int FColor { get; set; }
        /// <summary> klic modulu (DDK.FDK02) </summary>
        public string FKey { get; set; } = "";
        /// <summary> rez ("1") - v datech VME19 se neplni </summary>
        public string FRez { get; set; } = "";

        // --- dalsi sloupce VFP tmv (VME19_01TMV, VME19_READ01) ---
        /// <summary> poradi zaznamu DDK.FDK01 </summary>
        public string FDK01 { get; set; } = "";
        /// <summary> tvar modulu DDD.FDD01 </summary>
        public string FDD01 { get; set; } = "";
        /// <summary> delkova tolerance: 1 '+', 2 '-', 0/3 '0' (DDK.FDK30) </summary>
        public string FTollX { get; set; } = "";
        public int FTolA { get; set; }
        public int FTolB { get; set; }
        public int FTolL { get; set; }
        public int FTolD { get; set; }
        /// <summary> % hmotnosti modulu (DDK.FDK61) </summary>
        public double FDgPz { get; set; }
        /// <summary> nazev tvaru modulu - prvni slovo DDD.FDD02 </summary>
        public string FTextMod { get; set; } = "";
        /// <summary> nakovek: strana (DDL.FDL08: 1, 3 vlevo; jinak vpravo) </summary>
        public int F2701 { get; set; }
        /// <summary> nakovek: typ (DDL.FDL02) </summary>
        public string F2702 { get; set; } = "";
        /// <summary> nakovek: pocet / mnozstvi (DDL.FDL03) </summary>
        public int F2703 { get; set; }
        /// <summary> nakovek: jednotka mnozstvi (DDL.FDL04) </summary>
        public string F2704 { get; set; } = "";
        public int F2705 { get; set; }
        public int F2706 { get; set; }
        public int F2707 { get; set; }
        public int F2709 { get; set; }
        public int F2710 { get; set; }
        /// <summary> hmotnost modulu (DDK.FDK60) </summary>
        public double FHmot { get; set; }
        /// <summary> nakovek zadan rucne "R" (DDL.FDL10) </summary>
        public string FNRucne { get; set; } = "";

        // --- pomocne sloupce vypoctu hmotnosti (VFP tmv N(6,2), VME19_A_HMOTNOST) - kovane rozmery v dm ---
        /// <summary> VFP tmv.fah - kovany rozmer A / D v dm </summary>
        public double FAh { get; set; }
        /// <summary> VFP tmv.fbh - kovany rozmer B v dm </summary>
        public double FBh { get; set; }
        /// <summary> VFP tmv.fdh - kovany prumer diry v dm </summary>
        public double FDh { get; set; }
        /// <summary> VFP tmv.flh - kovana delka v dm </summary>
        public double FLh { get; set; }
        /// <summary> VFP tmv.f2705h - delka nakovku v dm </summary>
        public double F2705h { get; set; }
        /// <summary> VFP tmv.f2706h - rozmer D / A nakovku v dm </summary>
        public double F2706h { get; set; }
        /// <summary> VFP tmv.f2707h - rozmer H / B nakovku v dm </summary>
        public double F2707h { get; set; }

        public Modul Kopie() => (Modul)MemberwiseClone();

        public override string ToString() => $"{FSort} {FTyp} {FOzn} A{FAc}/{FAk} B{FBc}/{FBk} L{FLc}/{FLk} D{FDc}/{FDk}{(FNakovek ? " nakovek " + FTypNak : "")}";
    }

    /// <summary>
    /// celkove rozmery vykovku - VFP cursor CelkR (libgnacrt CelkREmpty, plni VME19_A_MODULY)
    /// </summary>
    public class CelkoveRozmery
    {
        public int FLk { get; set; }
        public int FLc { get; set; }
        public int FLtp { get; set; }
        public int FLtm { get; set; }
        public int FDk { get; set; }
        public int FDc { get; set; }
        public int FDtp { get; set; }
        public int FDtm { get; set; }
        public string FMatrice1 { get; set; } = "";
        public string FMatrice2 { get; set; } = "";
        public string FMatrice3 { get; set; } = "";
        public string FMatrice4 { get; set; } = "";
        public string FPom { get; set; } = "";
        public string FPomK { get; set; } = "";
    }

    /// <summary>
    /// pomocne funkce pro vernost VFP
    /// </summary>
    public static class Vfp
    {
        /// <summary> VFP ROUND(x, 0) / zapis do sloupce N(n) bez desetin - polovina od nuly </summary>
        public static int N(double x) => (int)Math.Round( x, 0, MidpointRounding.AwayFromZero );

        /// <summary> VFP ROUND(x, d) </summary>
        public static double Round(double x, int d) => Math.Round( x, d, MidpointRounding.AwayFromZero );

        /// <summary> VFP TRIMSTR / ALLTRIM(STR(n)) - cele cislo (STR bez desetin zaokrouhluje) </summary>
        public static string Str(double x) => N( x ).ToString( System.Globalization.CultureInfo.InvariantCulture );

        /// <summary> VFP TRANSFORM(n, '@Z 99999') - nula = mezery, jinak cislo zarovnane vpravo na sirku masky </summary>
        public static string TransformZ(double x, int sirka)
        {
            int n = N( x );
            return n == 0 ? new string( ' ', sirka ) : n.ToString( System.Globalization.CultureInfo.InvariantCulture ).PadLeft( sirka );
        }
    }
}
