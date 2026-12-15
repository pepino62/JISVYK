using JISVYK.VykovekUtility;

namespace JISVYK.Kresleni
{
    /// <summary>
    /// graficky prvek nacrtu vykovku - jeden radek VFP cursoru Tmg (libgnacrt TmgCreEmpty)
    /// <br>souradnice jsou pixely kreslici plochy, osa Y nahoru (prevod na obrazovku VykovekKresleni - VFP NCanvas.TrX / TrY)</br>
    /// <br>VFP sloupce F1X..F3Y jsou N(3) - kazda vkladana hodnota se zaokrouhli na cele cislo (polovina od nuly)</br>
    /// </summary>
    public class Prvek
    {
        /// <summary> poradi prvku "0001" ... (VFP FPoradi C(4); osa vykovku "01") - kresli se v poradi vlozeni </summary>
        public string Poradi { get; set; } = "";
        /// <summary>
        /// typ prvku (VFP FTyp): 2 usecka, 3 kruznice, 4 kruhovy oblouk, 5 text, 6 stara bitmapa (negativ), 7 elipticky oblouk,
        /// 8 srafy v elipticke vyseci, 9 srafy v obdelniku, A srafy v trojuhelniku, B vyplneny (bily) trojuhelnik, C bitmapa
        /// </summary>
        public string Typ { get; set; } = "";
        public int X1 { get; set; }     // VFP F1X
        public int Y1 { get; set; }     // VFP F1Y
        public int X2 { get; set; }     // VFP F2X
        public int Y2 { get; set; }     // VFP F2Y
        public int X3 { get; set; }     // VFP F3X
        public int Y3 { get; set; }     // VFP F3Y
        /// <summary> druh cary (1 silna, 2 tenka, 3 cerchovana, 4 carkovana, S stredni) / velikost pisma / typ srafovani (VFP FCara C(1)) </summary>
        public string Cara { get; set; } = "";
        /// <summary> text (VFP FText C(80)) - ` prumer, @ plus-minus, ~ stupne </summary>
        public string Text { get; set; } = "";
        /// <summary> barva: 0 cerna, 1 cervena, 2 modra, 3 zelena, 4 fialova, jinak seda (VFP FColor N(1) - barva aktualniho modulu) </summary>
        public int Barva { get; set; }
        /// <summary> barva RGB (VFP FWColor N(8)); 0 = nenastavena - pouzije se Barva </summary>
        public int WBarva { get; set; }
        /// <summary> zdroj (VFP FSource): G = graficky nacrt (typ 8 se kresli jinak); generator nechava prazdne </summary>
        public string Zdroj { get; set; } = "";

        public Prvek() { }

        /// <summary> novy prvek - souradnice se zaokrouhli jako pri zapisu do VFP sloupce N(3) </summary>
        public Prvek(string poradi, string typ, double x1, double y1, double x2, double y2, double x3, double y3, string cara, string text, int barva)
        {
            Poradi = poradi ?? "";
            Typ = typ ?? "";
            X1 = Vfp.N( x1 );
            Y1 = Vfp.N( y1 );
            X2 = Vfp.N( x2 );
            Y2 = Vfp.N( y2 );
            X3 = Vfp.N( x3 );
            Y3 = Vfp.N( y3 );
            Cara = string.IsNullOrEmpty( cara ) ? "" : cara.Substring( 0, 1 );        // VFP C(1)
            text = text ?? "";
            Text = text.Length > 80 ? text.Substring( 0, 80 ) : text;                  // VFP C(80)
            Barva = barva;
        }

        public override string ToString() => $"{Poradi} {Typ} [{X1},{Y1}] [{X2},{Y2}] [{X3},{Y3}] {Cara} {Text}";
    }
}
