using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace JISVYK.VykovekUtility
{
    /// <summary>
    /// vypocty vykovku - VFP VME19_A_ZATRIDENI, A_DELTOL, A_TOLERANCE, A_VYPOCTY(_N / _X), A_HMOTNOST(_ROUND), A_POMERY, A_ROZMERY_OK, A_TVAR, A_ZMENA
    /// <br>klice DDE.FDE01 / FSKUP / FDG01 jsou v DB zarovnane vpravo (' 1', ' 9', '12') - porovnani vzdy pres <see cref="Klic2"/></br>
    /// <br>ZDAS neni projekt JISDME ani METIS - jejich vetve (Tusla, Vitkovice) se nepouzivaji</br>
    /// </summary>
    public partial class Vykovek
    {
        /// <summary> VFP tmq.fhrub - informativni vykovek hrubovny (bez hledani procent, tolerance nulove, bez tvarove kontroly) </summary>
        public bool Hrubovna { get; set; }

        #region <<< Zaloha (VFP _tmv / _tmx) >>>

        List<Modul> zalohaModulu;
        RidiciUdaje zalohaTmx;

        /// <summary> existuje zaloha pred editaci / vypoctem (VFP USED('_tmv')) </summary>
        public bool JeZaloha => zalohaModulu != null;

        /// <summary> zaloha modulu a ridicich udaju (VFP VME19_X_GET_WHEN / VME19_A_VYPOCTY: SELECT * FROM tmv INTO CURSOR _tmv) </summary>
        public void UlozZalohu()
        {
            zalohaModulu = Moduly.Select( m => m.Kopie() ).ToList();
            zalohaTmx = Tmx.Kopie();
        }

        /// <summary> zrusi zalohu (VFP USE IN '_tmv', '_tmx') </summary>
        public void ZrusZalohu()
        {
            zalohaModulu = null;
            zalohaTmx = null;
        }

        /// <summary> obnovi moduly a ridici udaje ze zalohy (nove instance Modul / RidiciUdaje; seznam Moduly zustava stejny objekt) </summary>
        void ObnovZeZalohy()
        {
            if (zalohaModulu == null)
                return;
            Moduly.Clear();
            Moduly.AddRange( zalohaModulu.Select( m => m.Kopie() ) );
            Tmx = zalohaTmx.Kopie();
        }

        #endregion

        #region <<< Rizeni vypoctu (VFP VME19_A_VYPOCTY, A_VYPOCTY_X) >>>

        /// <summary>
        /// VFP VME19_A_VYPOCTY: zatrideni, pak (par '1' a ne mazani nakovku) tolerance + kovane rozmery + tvarova kontrola, (par '1' / '2') hmotnost, naplneni modulu
        /// <br>nakovek = true: maze se nakovek - kovane rozmery se neprepocitavaji (VFP lnak)</br>
        /// </summary>
        public void Vypocty(string par, bool nakovek = false)
        {
            par = par ?? "";
            Zatrideni();
            if (Moduly.Count == 0)
            {
                var x = Tmx;
                x.FIsVypocet = "";
                x.FSkup = "";
                x.FDE01 = "";
                x.FDG01 = "";
                x.FTypText1 = "";
                x.FTypText2 = "";
                x.FZkr = "";
                x.FPtz = "";
                x.FDH01 = "";
                x.FListMod = "";
                x.FListNak = "";
                x.F40C = x.F40K = x.F40TP = x.F40TM = 0;
                x.F1826 = 0;
                x.F1926 = x.F1927 = x.F1928 = x.F1929 = 0;
            }
            else
            {
                UlozZalohu();
                bool lok = true;
                if (par == "1" && !nakovek)
                    lok = VypoctyKovane();
                if (lok && (par == "1" || par == "2"))
                    Hmotnost();
                ZrusZalohu();
            }
            NaplnModuly();
            // VFP: A_SLOUPCE + GRD_REFRESH - obnovi UI
        }

        /// <summary>
        /// VFP VME19_A_VYPOCTY_X: tolerance a kovane rozmery, tvarova kontrola (pripadne zmena tvaru), sladeni nakovku
        /// <br>false = vypocet neprobehl (obnoveno ze zalohy, pokud existuje) nebo se zmenil tvar - hmotnost se nepocita</br>
        /// </summary>
        public bool VypoctyKovane()
        {
            bool lok = true;
            if (Tolerance() == 0)
            {
                string ctyp = RozmeryOk();
                if (VfpRovno( ctyp, "!" ))
                {
                    // neproslo tvarovou kontrolou - neni novy tvar - obnovi ze zalohy
                    // VFP bez zalohy (editace z dialogu VME19_1) skonci chybou 'Alias _TMV not found' - zde se jen neobnovuje
                    ObnovZeZalohy();
                    lok = false;
                }
                else if (!VfpRovno( ctyp, Klic2( Tmx.FDE01 ) ))
                {
                    // neproslo tvarovou kontrolou - je novy tvar
                    Zmena( ctyp );
                    lok = false;
                }
            }
            else
            {
                // chyba vypoctu toleranci (i vicekus = 2) - obnovi ze zalohy
                ObnovZeZalohy();
                lok = false;
            }
            VypoctyNakovku();
            return lok;
        }

        #endregion

        #region <<< Zatrideni (VFP VME19_A_ZATRIDENI, A_TVAR, A_ZMENA) >>>

        /// <summary>
        /// VFP VME19_A_ZATRIDENI: z tvarove sestavy modulu urci typ vykovku (DDE) a jeho udaje do Tmx
        /// <br>pri zmene skupiny norem (DDE.FDH01) vynuluje normu, hmotnosti a kovane rozmery a sladi nakovky</br>
        /// <br>false = rucni tvar 90 nebo typ nenalezen v DDE</br>
        /// </summary>
        public bool Zatrideni()
        {
            var x = Tmx;
            string csest = "", cnak = "", ctyp = "  ";
            if (x.FDF01 == "90")
                return false;
            int ni = Moduly.Count( m => !m.FNakovek );
            switch (x.FDF01)
            {
                case "01":
                    // podelne
                    if (ni == 1)
                    {
                        // C osazeny s kuzelem, A konstantni kruh, B konstantni kvadrat
                        foreach (Modul m in Moduly)
                        {
                            if (!m.FNakovek)
                            {
                                ctyp = m.FDD01 == "C" ? "20" : m.FDD01 == "A" ? " 1" : " 2";
                                csest = m.FDD01;
                            }
                            else
                                cnak += m.FNRucne == "R" && m.F2702 == "N" ? m.FTyp : m.F2702;
                        }
                    }
                    else if (ni > 1)
                    {
                        bool lpros = Prosazeni( out csest, out cnak );
                        if (csest.Contains( "C" ))
                            ctyp = lpros ? "55" : "20";            // kuzelova prosazena / osazena
                        else if (csest.Contains( "A" ) && csest.Contains( "B" ))
                            ctyp = lpros ? " 8" : " 5";            // kombinovana
                        else if (csest.Contains( "A" ))
                            ctyp = lpros ? " 6" : " 3";            // kruhova
                        else
                            ctyp = lpros ? " 7" : " 4";            // kvadrat
                    }
                    break;

                case "02":
                    // pouzdra
                    if (ni == 1)
                    {
                        // D pouzdro neosazene konstantni, P pouzdro neosazene kuzelove
                        foreach (Modul m in Moduly)
                        {
                            if (!m.FNakovek)
                            {
                                ctyp = m.FDD01 == "D" ? " 9" : "50";
                                csest = m.FDD01;
                            }
                            else
                                cnak += m.F2702;
                        }
                    }
                    else if (ni > 1)
                    {
                        bool lpros = Prosazeni( out csest, out cnak );
                        if (csest.Contains( "Q" ) || csest.Contains( "R" ))
                            ctyp = lpros ? "52" : "51";            // s kuzelem
                        else
                            ctyp = lpros ? "11" : "10";            // kruhove
                    }
                    break;

                case "03":
                    // krouzek
                    ctyp = "12";
                    foreach (Modul m in Moduly)
                    {
                        if (!m.FNakovek)
                            csest += m.FDD01;
                        else
                            cnak += m.F2702;
                    }
                    break;

                case "04":
                    // kotouce
                    foreach (Modul m in Moduly)
                    {
                        if (!m.FNakovek)
                        {
                            ctyp = m.FDD01 == "E" ? "14" : m.FDD01 == "F" ? "15" : m.FDD01 == "G" ? "16" : "17";
                            csest = m.FDD01;
                        }
                        else
                            cnak += m.F2702;
                    }
                    break;

                case "05":
                    // kotouce v pripravku
                    if (ni == 1)
                    {
                        foreach (Modul m in Moduly)
                        {
                            if (!m.FNakovek)
                            {
                                if (ZnakV( m.FDD01, "JKN" ))
                                {
                                    ctyp = "18";
                                    csest = m.FDD01;
                                }
                                else if (ZnakV( m.FDD01, "LMO" ))
                                {
                                    ctyp = "19";
                                    csest = m.FDD01;
                                }
                            }
                            else
                                cnak += m.F2702;
                        }
                    }
                    else if (ni > 1)
                    {
                        foreach (Modul m in Moduly)
                        {
                            if (!m.FNakovek)
                                csest += m.FDD01;
                            else
                                cnak += m.F2702;
                        }
                        int pocetN = csest.Count( c => c == 'N' ), pocetO = csest.Count( c => c == 'O' );
                        if (csest.Contains( "N" ))
                            // stopka nederovana: hlava okovana J / neokovana (pro 2 stopky neexistuje tvar)
                            ctyp = csest.Contains( "J" ) ? (pocetN == 2 ? "60" : "62") : (pocetN == 2 ? "60" : "18");
                        else if (csest.Contains( "O" ))
                            // stopka derovana: hlava okovana L / neokovana
                            ctyp = csest.Contains( "L" ) ? (pocetO == 2 ? "61" : "19") : (pocetO == 2 ? "61" : "63");
                    }
                    break;
            }

            DataRow r = Radek( "VYK_ZDDE", "SELECT * FROM dde WHERE fde01 = @k", P( "k", Klic2( ctyp ) ), false );
            if (r == null)
            {
                Zprava( "Chyba zatřídění výkovku" );
                return false;
            }
            bool lprid = S( r, "fdh01" ).Trim() == (x.FDH01 ?? "").Trim();
            x.FListMod = csest;
            x.FListNak = cnak;
            x.FDE01 = S( r, "fde01" );
            x.FSkup = S( r, "fskup" );
            x.FDG01 = S( r, "fdg01" );
            x.FTypText1 = S( r, "ftext1" );
            x.FTypText2 = S( r, "ftext2" );
            x.FZkr = S( r, "fzkr" );
            x.FPtz = S( r, "fptz" );
            x.FDH01 = S( r, "fdh01" );
            if (!lprid)
            {
                // jina skupina norem - vynuluje normu, vysledky a kovane rozmery
                x.FIsVypocet = "";
                x.FDH02 = x.FDH05 = x.FDH04 = x.FDH06 = "";
                x.F1826 = 0;
                x.F1926 = x.F1927 = x.F1928 = x.F1929 = 0;
                x.FTusla = 0;
                x.F40C = x.F40K = x.F40TP = x.F40TM = 0;
                foreach (Modul m in Moduly)
                {
                    m.FAk = m.FBk = m.FLk = m.FDk = 0;
                    m.FAtp = m.FAtm = m.FBtp = m.FBtm = m.FLtp = m.FLtm = m.FDtp = m.FDtm = 0;
                }
                VypoctyNakovku();
            }
            return true;
        }

        /// <summary>
        /// VFP VME19_A_ZATRIDENI (ni > 1): sestava tvaru, nakovky a priznak prosazeni (prumer klesne a pak zase vzroste)
        /// <br>VFP ax[3] se nikdy nenastavuje - podminka ax[3]=0 plati vzdy</br>
        /// </summary>
        bool Prosazeni(out string csest, out string cnak)
        {
            csest = "";
            cnak = "";
            bool lpros = false;
            int a1 = 0, a2 = 0, ni = 0;
            foreach (Modul m in Moduly)
            {
                if (!m.FNakovek)
                {
                    ni++;
                    if (ni == 1)
                    {
                        csest = m.FDD01;
                        a1 = m.FAc;
                    }
                    else
                    {
                        if (a2 == 0 && m.FAc > a1)
                            a1 = m.FAc;
                        else if (a2 == 0 && m.FAc < a1)
                            a2 = m.FAc;
                        else if (a2 > 0 && m.FAc < a2)
                            a2 = m.FAc;
                        else if (a2 > 0 && m.FAc > a2)
                            lpros = true;
                        csest += m.FDD01;
                    }
                }
                else
                    cnak += m.F2702;
            }
            return lpros;
        }

        /// <summary>
        /// VFP VME19_A_TVAR: udaje typu vykovku (DDE) do ridicich udaju cil (VFP vzdy _tmx; null = Tmx), vynuluje normu, delky a hmotnosti
        /// </summary>
        public void Tvar(string typ, RidiciUdaje cil = null)
        {
            var x = cil ?? Tmx;
            DataRow r = Radek( "VYK_TDDE", "SELECT * FROM dde WHERE fde01 = @k", P( "k", Klic2( typ ) ), false );
            x.FIsVypocet = "";
            x.FIsNak = "";
            x.FSkup = Sn( r, "fskup" );
            x.FDE01 = Sn( r, "fde01" );
            x.FDG01 = Sn( r, "fdg01" );
            x.FTypText1 = Sn( r, "ftext1" );
            x.FTypText2 = Sn( r, "ftext2" );
            x.FZkr = Sn( r, "fzkr" );
            x.FPtz = Sn( r, "fptz" );
            x.FDH01 = Sn( r, "fdh01" );
            x.FListMod = "";
            x.FListNak = "";
            x.F40C = x.F40K = x.F40TP = x.F40TM = 0;
            x.F1826 = 0;
            x.F1926 = x.F1927 = x.F1928 = x.F1929 = 0;
            x.FTusla = 0;
            x.FAX = x.FBX = x.FLX = x.FDX = x.F26X = x.F40X = 0;
            x.FDad = 0;
            x.FDH02 = x.FDH05 = x.FDH04 = x.FDH06 = x.FDH03 = "";
        }

        /// <summary>
        /// VFP VME19_A_ZMENA: zmena tvaru po tvarove kontrole (typ ' 1' hridel, '12' krouzek, ' 9' pouzdro, jinak kotouc)
        /// <br>nove ridici udaje (zatrideni DDF + typ DDE, ostatni prazdne krome priznaku PTZ / nakovku z postupu),
        /// nakovky se vymazou, moduly dostanou tvar typu (DDE.FDD01) a jen ciste rozmery + delkove pridavky</br>
        /// </summary>
        public void Zmena(string typ)
        {
            string k = Klic2( typ );
            // VFP: neobslouzeno 39, 42
            string cfdf01 = k == " 1" ? "01" : k == "12" ? "03" : k == " 9" ? "02" : "04";
            DataRow f = Radek( "VYK_ZDDF", "SELECT * FROM ddf WHERE fdf01 = @k", P( "k", cfdf01 ), false );
            RidiciUdaje stary = Tmx;
            var n = new RidiciUdaje
            {
                FDF01 = Sn( f, "fdf01" ),
                FDF01X = Sn( f, "fdf01" ),
                FDF05 = Sn( f, "fdf05" ),
                FDF06 = Sn( f, "fdf06" ),
                FOsa = Sn( f, "fdf08" ),
                FTvar = Sn( f, "fdf09" ),
                FModuly = Sn( f, "fdf10" ),
                FModNak = Sn( f, "fdf11" ),
                FPocMod = f == null ? 0 : I( f, "fdf12" ),
                FPocNak = f == null ? 0 : I( f, "fdf13" ),
                // C# navic (jen zobrazeni, VFP tmx je nema)
                FDA30 = stary.FDA30,
                FDA31 = stary.FDA31
            };
            Tvar( k, n );
            Tmx = n;

            // tvar modulu podle noveho typu (VFP xVQS dde.fdd01, ddd.fdd03 / fdd02 - pro vsechny moduly stejny)
            DataRow d = Radek( "VYK_ZDDE2", "SELECT fdd01 FROM dde WHERE fde01 = @k", P( "k", Klic2( n.FDE01 ) ), false );
            string cfdd01 = Sn( d, "fdd01" ).Trim();
            TvarModulu t = TvarDDD( cfdd01 );
            string ctyp = t?.Fdd03 ?? "";
            string cmodul = (t?.Fdd02 ?? "").PadRight( 15 ).Substring( 0, 15 ).TrimEnd();     // VFP ftextmod c(15) - cely nazev tvaru
            var nove = new List<Modul>();
            foreach (Modul m in Moduly.Where( m => !m.FNakovek ))
                nove.Add( new Modul
                {
                    FOsa = n.FOsa,
                    FTextMod = cmodul,
                    FTyp = ctyp,
                    FDD01 = cfdd01,
                    FAc = m.FAc,
                    FBc = m.FBc,
                    FLc = m.FLc,
                    FDc = m.FDc,
                    FTolA = m.FTolA,
                    FTolB = m.FTolB,
                    FTolD = m.FTolD,
                    FTolL = m.FTolL,
                    FTollX = m.FTollX,
                    FKey = m.FKey,
                    FDK01 = m.FDK01,
                    // VFP fsort zustava prazdne (poradi = poradi vlozeni) - zde precislovano
                    FSort = (nove.Count + 1).ToString( "000" )
                } );
            n.FListMod = string.Concat( nove.Select( m => m.FDD01 ) );
            n.FListNak = "";
            n.F1830 = stary.F1830;
            n.FIsPtz = stary.FIsPtz;
            n.FIsNak = stary.FIsNak;
            n.FPtzText = stary.FPtzText;
            n.FNakText = stary.FNakText;
            Moduly.Clear();
            Moduly.AddRange( nove );
        }

        #endregion

        #region <<< Delkove tolerance (VFP VME19_A_DELTOL) >>>

        /// <summary>
        /// VFP VME19_A_DELTOL: smer delkoveho pridavku modulu (FTolL 1 '+', 0 '0', -1 '-') podle prubehu prumeru; FTollX pro vsechny moduly
        /// <br>volat jen u zatrideni 01 / 02 / 13 (podelne, pouzdra, napravy)</br>
        /// </summary>
        public void DelkoveTolerance()
        {
            // moduly s typem D, Q, <, >, a v poradi FSort
            List<Modul> kurz = Moduly.Where( m => ZnakV( m.FTyp, "DQ<>a" ) ).ToList();
            int a1 = 0, a2 = 0, a3 = 0;
            string ctyp = " ";
            for (int i = 0; i < kurz.Count; i++)
            {
                Modul m = kurz[ i ];
                string typ = Zn( m.FTyp );
                a1 = a2;
                a2 = a3;
                a3 = typ == "<" ? m.FBc : m.FAc;
                // VFP SKIP -1 na prvnim zaznamu: BOF, ukazatel zustava na prvnim zaznamu (zapis jde do nej)
                Modul pred = kurz[ Math.Max( i - 1, 0 ) ];
                bool vetsi = a3 > a2 || (a3 == a2 && (VfpObs( ctyp, "<" ) || (ctyp == "D" && typ == "Q")));
                if (a1 == 0 && a2 == 0)
                    m.FTolL = 1;
                else if (a1 == 0)
                {
                    if (vetsi)
                    {
                        m.FTolL = 1;
                        pred.FTolL = 0;
                    }
                    else
                    {
                        m.FTolL = 0;
                        pred.FTolL = 1;
                    }
                }
                else if (vetsi)
                {
                    m.FTolL = 1;
                    if (a2 < a1)
                        pred.FTolL = -1;
                    else if (a3 == a2 && ctyp == "D" && typ == "Q")
                        pred.FTolL = -1;
                    else
                        pred.FTolL = 0;
                }
                else
                    m.FTolL = 0;
                ctyp = typ;
            }
            // VFP: UPDATE tmv SET ftollx - vsechny zaznamy vcetne nakovku
            foreach (Modul m in Moduly)
                m.FTollX = m.FTolL == 1 ? "1" : m.FTolL == 0 ? "3" : "2";
        }

        #endregion

        #region <<< Tolerance a kovane rozmery (VFP VME19_A_TOLERANCE) >>>

        /// <summary> VFP cursor _prid - pridavky a tolerance z tabulky PRIDAVKY </summary>
        sealed class PridRadek
        {
            public int FPrid, FPrid_D;
            public double FTolP, FTolM, FTolP_D, FTolM_D;
        }

        /// <summary>
        /// VFP VME19_A_TOLERANCE: PTZ (pridavek na zkousky), pridavky a tolerance z PRIDAVKY, kovane rozmery modulu, delka cista / kovana a jeji tolerance
        /// <br>navrat: 0 ok, 2 vicekus (nic se nepocita), 3 rozmer mimo tabulky, -1 rucni tvar / chybi norma / chyba</br>
        /// </summary>
        public int Tolerance()
        {
            var x = Tmx;
            if (x.FDF01 == "90")
                return -1;
            if ((x.FDH02 ?? "").Trim().Length == 0 && x.FVicekus != "A")
            {
                Zprava( "Není zadaná norma pro výpočet tolerancí" );
                return -1;
            }
            int xret = 0;
            string fde01 = Klic2( x.FDE01 ), fskup = Klic2( x.FSkup );
            string fptz = (x.FPtz ?? "").Trim(), fdh06 = (x.FDH06 ?? "").Trim();
            try
            {
                // VFP SET FILTER TO !fnakovek IN tmv
                List<Modul> mods = Moduly.Where( m => !m.FNakovek ).ToList();
                // max prurezovy rozmer
                int nr11 = mods.Count > 0 ? mods.Max( m => m.FAc ) : 0;
                int nr12 = mods.Count > 0 ? mods.Max( m => m.FBc ) : 0;
                int nr1 = Math.Max( nr11, nr12 );
                // stredni prurez (GO TOP - prvni modul)
                Modul prvni = mods.FirstOrDefault();
                double nr2 = prvni == null ? 0 : (prvni.FAc + prvni.FBc) / 2.0;
                // celkova cista delka (+ delky nakovku Z / z)
                int nr3 = mods.Sum( m => m.FLc );
                x.F40C = nr3;
                nr3 += Moduly.Where( m => m.FNakovek && ZnakV( m.F2702, "Zz" ) ).Sum( m => m.FLc );

                // na rozmery - kovane rozmery
                bool kov = x.F1830 == "R" && (Hlavicka.F802 ?? "").ToUpper().Contains( "KOV" );
                if (kov)
                {
                    if (x.FVicekus == "A")
                        return 2;       // jako vicekus - nehleda se nic
                }
                else if (fptz.Length == 0)
                {
                    // nebyla vybrana norma PTZ
                }
                else if (x.FIsPtz == "R")
                {
                    // PTZ opraveno rucne - vynecha prepocet
                }
                else
                {
                    if (x.FIsPtz == "A")
                    {
                        // hleda D nebo nejblizsi vyssi
                        DataRow r = Radek( "VYK_PRID1", "SELECT TOP 1 * FROM pridavky WHERE nazev = @n AND prumer >= @p ORDER BY prumer, delka",
                            P( "n", fptz, "p", nr1 ), true );
                        if (r == null)
                        {
                            Zprava( "- CHYBA -\n\nZadané rozměry mimo rozsah tabulek !\n\nRozměr D/A: " + nr1 + ",název: " + fptz
                                + " - PŘÍDAVKY.DBF\n\nZkontrolujte prosím zadané čisté rozměry !" );
                            return 3;
                        }
                        // mimo krouzky a kotouce (ty maji zadan jenom d)
                        if (!VfpObs( fskup, " 9-10" ))
                        {
                            int nr1x = I( r, "prumer" );
                            r = Radek( "VYK_PRID2", "SELECT TOP 1 * FROM pridavky WHERE nazev = @n AND prumer = @p AND @d <= delka ORDER BY delka",
                                P( "n", fptz, "p", nr1x, "d", nr3 ), true );
                            if (r == null)
                            {
                                Zprava( "- CHYBA -\n\nZadaná délka mimo rozsah tabulek !\n\nRozměr D/A: " + nr1x + ",název: " + fptz
                                    + " - PŘÍDAVKY.DBF\n\nZkontrolujte prosím zadané čisté rozměry !" );
                                return 3;
                            }
                        }
                        x.F1826 = I( r, "prid" );
                    }
                    // VFP: Case f1830 = 'V' .And. f1826 > 0 - PTZ pro vicekus uz existuje (nic)
                    if (x.FVicekus == "A")
                        return 2;       // pro vicekus konec
                }

                int nptz2 = Vfp.N( x.F1826 / 2.0 );     // METIS: cele PTZ
                double nrp1 = nr1 + nptz2, nrp2 = nr2 + nptz2;
                int nrp3 = nr3 + nptz2;

                if (fdh06.Length == 0)
                    return 0;           // nebyla vybrana norma (VFP xret = 0, kovane rozmery se nepocitaji)

                var prid = new List<PridRadek>();
                if (x.FXRucne == 1)
                {
                    // rucne opravene tolerance
                    prid.Add( new PridRadek
                    {
                        FPrid = x.FXPrid, FTolP = x.FXTolP, FTolM = x.FXTolM,
                        FPrid_D = x.FXPrid_D, FTolP_D = x.FXTolP_D, FTolM_D = x.FXTolM_D
                    } );
                }
                else
                {
                    bool sPrid = (x.FDH04 ?? "").Trim().Length > 0;
                    int nj = fde01 == " 2" ? 2 : 1;
                    for (int ni = 1; ni <= nj; ni++)
                    {
                        double nr1x = ni == 1 ? nrp1 : nrp2;
                        DataRow r = Radek( "VYK_PRID3", "SELECT TOP 1 * FROM pridavky WHERE nazev = @n AND prumer >= @p ORDER BY prumer",
                            P( "n", fdh06, "p", nr1x ), true );
                        if (r == null)
                        {
                            Zprava( "- CHYBA -\n\nZadané rozměry mimo rozsah tabulek !\n\nRozměr D/A: " + Vfp.Str( nr1x ) + ",název: " + fdh06
                                + " - PŘÍDAVKY.DBF\n\nZkontrolujte prosím zadané čisté rozměry !" );
                            xret = 3;
                            break;      // VFP EXIT ukonci jen FOR - vypocet pokracuje (s nulovymi pridavky)
                        }
                        int prumer = I( r, "prumer" );
                        r = Radek( "VYK_PRID4", "SELECT TOP 1 * FROM pridavky WHERE nazev = @n AND prumer = @p AND @d <= delka ORDER BY delka",
                            P( "n", fdh06, "p", prumer, "d", nrp3 ), true );
                        if (r == null)
                        {
                            Zprava( "- CHYBA -\n\nZadaná délka mimo rozsah tabulek !\n\nRozměr D/A: " + prumer + ",název: " + fdh06
                                + " - PŘÍDAVKY.DBF\n\nZkontrolujte prosím zadané čisté rozměry !" );
                            xret = 3;
                            break;
                        }
                        var p = new PridRadek
                        {
                            FPrid = sPrid ? I( r, "prid" ) : 0,
                            FTolP = D( r, "tolp" ),
                            FTolM = D( r, "tolm" ),
                            FPrid_D = sPrid ? I( r, "prid_d" ) : 0,
                            FTolP_D = D( r, "tolp_d" ),
                            FTolM_D = D( r, "tolm_d" )
                        };
                        prid.Add( p );
                        if (ni == 1)
                        {
                            x.FXPrid = p.FPrid;
                            x.FXTolP = Vfp.Round( p.FTolP, 1 );
                            x.FXTolM = Vfp.Round( p.FTolM, 1 );
                            x.FXPrid_D = p.FPrid_D;
                            x.FXTolP_D = Vfp.Round( p.FTolP_D, 1 );
                            x.FXTolM_D = Vfp.Round( p.FTolM_D, 1 );
                        }
                    }
                }

                // na rozmery - kovane rozmery - pridavky nulove
                if (kov)
                    foreach (PridRadek p in prid)
                        p.FPrid = p.FPrid_D = 0;

                // VFP _prid: aktualni zaznam = posledni vlozeny; prazdny kurzor = nulove hodnoty
                var prazdny = new PridRadek();
                PridRadek akt = prid.Count > 0 ? prid[ prid.Count - 1 ] : prazdny;
                PridRadek top = prid.Count > 0 ? prid[ 0 ] : prazdny;
                PridRadek Go(int n) => n >= 1 && n <= prid.Count ? prid[ n - 1 ] : throw new InvalidOperationException( "Record is out of range (_prid)." );

                if (Hrubovna)
                    KovaneHrubovna( mods, prvni, fde01 );
                else if (fde01 == " 2")
                {
                    // kvadrat konstantni - VFP tmv = prvni modul
                    if (prvni != null)
                    {
                        Modul m = prvni;
                        int ni = nr11 >= nr12 ? 1 : 2;
                        PridRadek p = Go( ni );
                        // mira A
                        double v = m.FAc + p.FPrid + nptz2;
                        m.FAk = Round5( v );
                        m.FAtp = R1( p.FTolP + (v - m.FAk) );
                        m.FAtm = R1( p.FTolM - (v - m.FAk) );
                        // mira B
                        p = Go( ni == 1 ? 2 : 1 );
                        v = m.FBc + p.FPrid + nptz2;
                        m.FBk = Round5( v );
                        m.FBtp = R1( p.FTolP + (v - m.FBk) );
                        m.FBtm = R1( p.FTolM - (v - m.FBk) );
                        // mira L (GO TOP)
                        p = top;
                        v = m.FLc + p.FPrid_D + nptz2;
                        m.FLk = Round5( v );
                        m.FLtp = R1( p.FTolP_D + (v - m.FLk) );
                        m.FLtm = R1( p.FTolM_D - (v - m.FLk) );
                        x.F40TP = Vfp.N( m.FLtp );
                        x.F40TM = Vfp.N( m.FLtm );
                    }
                }
                else if (fde01 == "36")
                {
                    // kruh valcovany hladky - nezaokrouhluje (Vitkovice) - VFP tmv = prvni modul, GO TOP _prid
                    if (prvni != null)
                    {
                        Modul m = prvni;
                        PridRadek p = top;
                        double v = m.FAc + (p.FPrid + nptz2) * m.FTolA;
                        m.FAk = Vfp.N( v );
                        m.FAtp = R1( p.FTolP + (v - m.FAk) );
                        m.FAtm = R1( p.FTolM - (v - m.FAk) );
                        m.FDk = Vfp.N( m.FDc + (p.FPrid + nptz2) * m.FTolD );
                        double w = m.FDc - (p.FPrid + nptz2) - m.FDk;
                        m.FDtp = R1( p.FTolM + w );
                        m.FDtm = R1( p.FTolP - w );
                        m.FLk = Vfp.N( m.FLc + (p.FPrid_D + nptz2) * m.FTolL );
                        m.FLtp = R1( p.FTolP_D );
                        m.FLtm = R1( p.FTolM_D );
                        x.F40TP = Vfp.N( p.FTolP_D );
                        x.F40TM = Vfp.N( p.FTolM_D );
                    }
                }
                else
                {
                    PridRadek p = akt;
                    double ntol40 = 0;
                    foreach (Modul m in mods)
                    {
                        // rozmer A / D
                        double v = m.FAc + (p.FPrid + nptz2) * m.FTolA;
                        m.FAk = Round5( v );
                        m.FAtp = R1( p.FTolP + (v - m.FAk) );
                        m.FAtm = R1( p.FTolM - (v - m.FAk) );
                        // rozmer B
                        if (m.FBc != 0)
                        {
                            v = m.FBc + (p.FPrid + nptz2) * m.FTolB;
                            m.FBk = Round5( v );
                            m.FBtp = R1( p.FTolP + (v - m.FBk) );
                            m.FBtm = R1( p.FTolM - (v - m.FBk) );
                        }
                        // dira d ('10' kotouce - pridavek 1,5x)
                        if (m.FDc != 0)
                        {
                            int nprid = Vfp.N( p.FPrid * (fskup == "10" ? 1.5 : 1) );
                            m.FDk = Round5( m.FDc + (nprid + nptz2) * m.FTolD );
                            double w = m.FDc - (nprid + nptz2) - m.FDk;
                            m.FDtp = R1( p.FTolM + w );
                            m.FDtm = R1( p.FTolP - w );
                        }
                        // mira L
                        v = m.FLc + (p.FPrid_D + nptz2) * m.FTolL;
                        m.FLk = Round5( v );
                        double ntolx = v - m.FLk;
                        m.FLtp = R1( p.FTolP_D + ntolx );
                        m.FLtm = R1( p.FTolM_D - ntolx );
                        ntol40 += ntolx;
                    }
                    // celkova delka
                    x.F40TP = Vfp.N( p.FTolP_D + ntol40 );
                    x.F40TM = Vfp.N( p.FTolM_D - ntol40 );
                }

                if (Hrubovna)
                    x.F40TP = x.F40TM = 0;

                // celkova kovana delka, probehl vypocet
                x.F40K = mods.Sum( m => m.FLk );
                x.FIsVypocet = "1";
            }
            catch (Exception ex)
            {
                xret = -1;
                Zprava( "-- Zpráva o chybě --\n\nChyba :   " + ex.Message );
            }
            return xret;
        }

        /// <summary> VFP VME19_A_TOLERANCE vetev tmq.fhrub: kovane = ciste rozmery, tolerance nulove </summary>
        void KovaneHrubovna(List<Modul> mods, Modul prvni, string fde01)
        {
            var x = Tmx;
            if (fde01 == " 2" || fde01 == "36")
            {
                // kvadrat konstantni / kruh valcovany hladky - jen prvni modul (VFP tmv po GO TOP)
                if (prvni != null)
                {
                    Modul m = prvni;
                    m.FAk = m.FAc;
                    m.FAtp = m.FAtm = 0;
                    if (fde01 == " 2")
                    {
                        m.FBk = m.FBc;
                        m.FBtp = m.FBtm = 0;
                    }
                    else
                    {
                        m.FDk = m.FDc;
                        m.FDtp = m.FDtm = 0;
                    }
                    m.FLk = m.FLc;
                    m.FLtp = m.FLtm = 0;
                }
            }
            else
            {
                foreach (Modul m in mods)
                {
                    m.FAk = m.FAc;
                    m.FAtp = m.FAtm = 0;
                    if (m.FBc != 0)
                    {
                        m.FBk = m.FBc;
                        m.FBtp = m.FBtm = 0;
                    }
                    if (m.FDc != 0)
                    {
                        m.FDk = m.FDc;
                        m.FDtp = m.FDtm = 0;
                    }
                    m.FLk = m.FLc;
                    m.FLtp = m.FLtm = 0;
                }
            }
            x.F40TP = x.F40TM = 0;
        }

        #endregion

        #region <<< Nakovky (VFP VME19_A_VYPOCTY_N) >>>

        /// <summary>
        /// VFP VME19_A_VYPOCTY_N: sladeni rozmeru nakovku s krajnim modulem (rozmery, dira, tvar kresleni)
        /// <br>nakovek vlevo (F2701 1, 3) bere modul za sebou, vpravo (2, 4) pred sebou; rucni nakovek jen typ N</br>
        /// </summary>
        public void VypoctyNakovku()
        {
            if (string.IsNullOrWhiteSpace( Tmx.FModNak ))
                return;
            int n = Moduly.Count;
            Modul At(int i) => i >= 0 && i < n ? Moduly[ i ] : new Modul();      // EOF = prazdny zaznam
            int pos = 0;
            while (pos < n)
            {
                Modul m = Moduly[ pos ];
                bool vlevo = m.F2701 == 1 || m.F2701 == 3, vpravo = m.F2701 == 2 || m.F2701 == 4;
                bool rucneN = m.FNRucne == "R" && m.F2702 == "N", auto = m.FNRucne == "A";
                if (m.FNakovek && (vlevo || vpravo) && (rucneN || auto))
                {
                    // sousedni modul: vlevo SKIP 1 (muze byt EOF), vpravo SKIP -1 (na prvnim zaznamu BOF - zustava na nem)
                    int iSoused = vlevo ? pos + 1 : Math.Max( pos - 1, 0 );
                    // zpet na nakovek: vpravo po BOF vede SKIP 1 az na druhy zaznam (VFP)
                    int iCil = vlevo ? pos : (pos == 0 ? 1 : pos);
                    Modul s = At( iSoused );
                    string sdd01 = Zn( s.FDD01 );
                    int nfak, nfbk, nfdk = s.FDk;
                    string ctvar = TvarDDD( (s.FDD01 ?? "").Trim() )?.Fdd07 ?? "";
                    if (rucneN)
                    {
                        // mistni, kovany vzorek - rozmery zadane rucne
                        nfak = m.F2706;
                        nfbk = m.F2707;
                        ctvar = nfak > 0 && nfbk > 0 ? "F" : (ZnakV( sdd01, "AC" ) ? "N" : ctvar);
                    }
                    else
                    {
                        string cf2702 = Zn( m.F2702 );
                        nfak = ZnakV( cf2702, "MK" ) ? m.F2706 : 0;
                        nfbk = ZnakV( cf2702, "MKz" ) ? m.F2707 : 0;
                        if (vlevo)
                        {
                            nfak = nfak > 0 ? nfak : ZnakV( sdd01, "R" ) ? s.FBk : s.FAk;
                            nfbk = nfbk == 0 && ZnakV( sdd01, "CPQ" ) ? s.FAk : nfbk == 0 ? s.FBk : nfbk;
                        }
                        else
                        {
                            nfak = nfak > 0 ? nfak : ZnakV( sdd01, "CPQ" ) ? s.FBk : s.FAk;
                            nfbk = nfbk == 0 ? s.FBk : nfbk;
                        }
                        if (sdd01 == "B")
                            ctvar = cf2702 == "z" ? "F" : "Y";
                        else
                            ctvar = cf2702 == "z" ? "E" : ZnakV( sdd01, "AC" ) ? "N" : ctvar;
                    }
                    if (iCil < n)
                    {
                        Modul c = Moduly[ iCil ];
                        c.FTyp = ctvar;
                        c.FDk = nfdk;
                        c.FAk = nfak;
                        c.FAc = nfak;
                        c.FBk = nfbk;
                        c.FBc = nfbk;
                        c.FLk = c.FLc;
                        c.F2706 = nfak;
                    }
                    pos = iCil;
                }
                pos++;
            }
        }

        #endregion

        #region <<< Hmotnost (VFP VME19_A_HMOTNOST, A_HMOTNO_ROUND) >>>

        /// <summary>
        /// VFP VME19_A_HMOTNOST: hmotnost modulu (FHmot), vypoctena F1926, kovana F1927 (procenta DDG), spotrebni F1928, nakovku F1929, % modulu FDgPz
        /// <br>navrat 0 ok, -1 chyba (nenalezena procenta, chyba vypoctu)</br>
        /// </summary>
        public int Hmotnost()
        {
            var x = Tmx;
            x.F1926 = x.F1927 = x.F1928 = x.F1929 = 0;
            int xret = 0;
            string fde01 = Klic2( x.FDE01 );
            var ahm = new int[ 4 ];
            try
            {
                // vypocet z poloviny PTZ (Vitkovice)
                int nj = x.FPolPtz == "1" ? 2 : 1;
                for (int ni = 1; ni <= nj; ni++)
                {
                    List<Modul> mods = Moduly.Where( m => !m.FNakovek ).ToList();
                    List<Modul> naks = Moduly.Where( m => m.FNakovek ).ToList();
                    foreach (Modul m in mods)
                    {
                        if (ni == 1)
                        {
                            m.FAh = m.FAk > 0 ? R2( m.FAk / 100.0 ) : 0;
                            m.FBh = m.FBk > 0 ? R2( m.FBk / 100.0 ) : 0;
                            m.FDh = m.FDk > 0 ? R2( m.FDk / 100.0 ) : 0;
                            m.FLh = m.FLk > 0 ? R2( m.FLk / 100.0 ) : 0;
                        }
                        else
                        {
                            m.FAh = m.FAk > 0 ? R2( (m.FAk + m.FAtp / 2 * m.FTolA) / 100 ) : 0;
                            m.FBh = m.FBk > 0 ? R2( (m.FBk + m.FBtp / 2 * m.FTolB) / 100 ) : 0;
                            m.FDh = m.FDk > 0 ? R2( (m.FDk + m.FDtp / 2 * m.FTolD) / 100 ) : 0;
                            m.FLh = m.FLk > 0 ? R2( (m.FLk + m.FLtp / 2 * m.FTolL) / 100 ) : 0;
                        }
                    }
                    if (ni == 1)
                        foreach (Modul m in naks)
                            m.F2705h = m.F2706h = m.FDh = m.F2707h = 0;
                    foreach (Modul m in naks.Where( m => !ZnakV( m.F2702, "MOK" ) ))
                    {
                        m.F2705h = m.F2705 > 0 ? R2( m.F2705 / 100.0 ) : 0;
                        m.F2707h = m.F2707 > 0 ? R2( m.F2707 / 100.0 ) : 0;
                        if (ni == 1)
                        {
                            m.F2706h = m.F2706 > 0 ? R2( m.F2706 / 100.0 ) : 0;
                            m.FDh = m.FDk > 0 ? R2( m.FDk / 100.0 ) : 0;
                        }
                        else
                        {
                            m.F2706h = m.F2706 > 0 ? R2( (m.F2706 + m.FAtp / 2 * m.FTolA) / 100 ) : 0;
                            m.FDh = m.FDk > 0 ? R2( (m.FDk + m.FDtp / 2 * m.FTolD) / 100 ) : 0;
                        }
                    }

                    // celkova delka, nejvetsi prumer, dira prvniho modulu
                    x.F40H = R2( mods.Sum( m => m.FLh ) );
                    x.F04H = R2( mods.Count > 0 ? mods.Max( m => m.FAh ) : 0 );
                    x.F05H = mods.Count > 0 ? mods[ 0 ].FDh : 0;

                    if (x.FTvar == "X")
                    {
                        // tvary X: valec / valec s dirou / kuzel / kuzel s dirou
                        foreach (Modul m in mods)
                        {
                            if (m.FBh == 0 && m.FDh == 0)
                                m.FHmot = R2( m.FAh * m.FAh * m.FLh * 6.16 );
                            else if (m.FBh == 0 && m.FDh > 0)
                                m.FHmot = R2( (m.FAh * m.FAh * m.FLh - m.FDh * m.FDh * m.FLh) * 6.16 );
                            else if (m.FBh > 0 && m.FDh == 0)
                                m.FHmot = R2( Math.Pow( (m.FAh + m.FBh) / 2, 2 ) * m.FLh * 6.16 );
                            else if (m.FBh > 0 && m.FDh > 0)
                                m.FHmot = R2( (Math.Pow( (m.FAh + m.FBh) / 2, 2 ) * m.FLh - m.FDh * m.FDh * m.FLh) * 6.16 );
                        }
                        // VFP: JISDME tvar 16 (Tusla) - ftusla - ZDAS ne
                        foreach (Modul m in naks)
                        {
                            if (m.FDh == 0)
                                m.FHmot = R2( m.F2706h * m.F2706h * m.F2705h * 6.16 );
                            else if (m.FDh > 0)
                                m.FHmot = R2( (m.F2706h * m.F2706h * m.F2705h - m.FDh * m.FDh * m.F2705h) * 6.16 );
                        }
                        x.F1926 = Vfp.N( R2( mods.Sum( m => m.FHmot ) ) );
                        // pro 100 % pricte nakovky, ostatni nakovky zvlast
                        x.F1926 = Vfp.N( x.F1926 + R2( naks.Where( m => m.F2703 == 100 ).Sum( m => m.FHmot ) ) );
                        x.F1929 = Vfp.N( R2( naks.Where( m => m.F2703 != 100 ).Sum( m => m.FHmot ) ) );
                    }
                    else
                    {
                        // sestavovane tvary
                        foreach (Modul m in mods)
                        {
                            string typ = Zn( m.FTyp );
                            if (typ == "D")
                                m.FHmot = R2( m.FAh * m.FAh * m.FLh * 6.16 );
                            else if (typ == "Q")
                                m.FHmot = R2( m.FAh * m.FBh * m.FLh * 7.85 );
                            else if (ZnakV( typ, "<>" ))
                                m.FHmot = R2( Math.Pow( (m.FAh + m.FBh) / 2, 2 ) * m.FLh * 6.16 );
                            // jine typy: FHmot zustava (VFP)
                        }
                        foreach (Modul m in naks.Where( m => Zn( m.F2702 ) != "M" && m.F2703 == 100 ))
                            m.FHmot = R2( m.F2707 == 0 ? m.F2706h * m.F2706h * m.F2705h * 6.16 : m.F2706h * m.F2707h * m.F2705h * 7.85 );
                        x.F1926 = Vfp.N( R2( Moduly.Where( m => !m.FNakovek || (Zn( m.F2702 ) != "M" && m.F2703 == 100) ).Sum( m => m.FHmot ) ) );
                    }

                    // pro hrubovnu nic nehleda
                    if (Hrubovna)
                        continue;

                    // hledani procent: podle typu (fdg02), jinak podle skupiny (fdg01)
                    string sloupec = "fdg02", klic = fde01;
                    DataRow p = Radek( "VYK_DDG1", "SELECT TOP 1 * FROM ddg WHERE fdg02 = @k ORDER BY fdg03, fdg04", P( "k", klic ), true );
                    if (p == null)
                    {
                        sloupec = "fdg01";
                        klic = Klic2( x.FDG01 );
                        p = Radek( "VYK_DDG2", "SELECT TOP 1 * FROM ddg WHERE fdg01 = @k ORDER BY fdg03, fdg04", P( "k", klic ), true );
                        if (p == null)
                        {
                            Zprava( "- CHYBA 1 -\n\nNenalezena % pro výpočet hmotnosti\n\ntvar " + fde01 + " v DDG.DBF" );
                            xret = -1;
                            break;
                        }
                    }

                    // vypocet pomeru
                    double nH, nL;
                    int af1 = I( p, "fdgaf1" );
                    if (af1 == 99)
                    {
                        // pole neurceno - delka vcetne nakovku 100 %
                        nL = x.F40H + R2( naks.Where( m => m.F2703 == 100 ).Sum( m => m.F2705h ) );
                        nH = Podil( nL, x.F04H );
                    }
                    else if (af1 > 0)
                    {
                        if (af1 == 40)
                            nL = x.F40H;
                        else if (af1 == 14)
                            nL = mods.Count > 0 ? mods[ 0 ].FLh : 0;
                        else
                        {
                            Zprava( "Vypocet hmotnosti - neurcena delka" );
                            nL = 0;
                        }
                        nH = Podil( nL, x.F04H );
                    }
                    else
                    {
                        // nejvetsi rozdil prumeru sousednich modulu -> pomer vetsiho k mensimu
                        List<double> ax = mods.Select( m => m.FAh ).ToList();
                        if (ax.Count <= 1)
                            nH = 1;
                        else
                        {
                            int imax = 0;
                            for (int i = 1; i < ax.Count - 1; i++)
                                if (Math.Abs( ax[ i ] - ax[ i + 1 ] ) > Math.Abs( ax[ imax ] - ax[ imax + 1 ] ))
                                    imax = i;
                            nH = Podil( Math.Max( ax[ imax ], ax[ imax + 1 ] ), Math.Min( ax[ imax ], ax[ imax + 1 ] ) );
                        }
                    }
                    // plne rozmery (nepodelene)
                    int afr = I( p, "fdgafr" );
                    double nR = afr != 0 ? (afr == 40 ? x.F40H * 100 : afr == 4 ? x.F04H * 100 : x.F26H * 100) : 0;

                    // VFP TEXTMERGE <<nR>> / <<nH>> - cisla do SQL textu se 2 desetinnymi misty (SET DECIMALS 2)
                    p = Radek( "VYK_DDG3", $"SELECT TOP 1 * FROM ddg WHERE {sloupec} = @k AND fdg04 >= @r AND fdg03 >= @h ORDER BY fdg03, fdg04",
                        P( "k", klic, "r", R2( nR ), "h", R2( nH ) ), true );
                    if (p == null)
                    {
                        Zprava( "- CHYBA 3 -\n\nNenalezena % pro výpočet hmotnosti\n\ntvar " + fde01 + " v DDG.DBF" );
                        xret = -1;
                        break;
                    }
                    double fdgp = D( p, "fdgp" ), fdgp1 = D( p, "fdgp1" ), fdgpz = D( p, "fdgpz" );
                    string fdgp2 = S( p, "fdgp2" );

                    // zapamatuje procento pro zabiracky
                    foreach (Modul m in Moduly)
                        m.FDgPz = R2( fdgpz );

                    if (ni == 1)
                    {
                        x.F1927 = Vfp.N( x.F1926 * fdgp );
                        // VFP: JISDME tvary 16 / 14 (Tusla) - ZDAS ne
                        x.F1928 = Vfp.N( x.F1926 * fdgp1 );
                        if (fdgp2 == "V")
                            // dalsi V - vyderek
                            x.F1928 = Vfp.N( x.F1928 + (x.F40H / 2 > x.F05H ? x.F05H : x.F40H / 2) * x.F05H * x.F05H * 6.16 );
                        x.F1929 = Vfp.N( x.F1929 * fdgp );
                    }
                    else
                        x.F1927 = x.F1926;

                    if (x.FTvar == "X")
                    {
                        foreach (Modul m in naks)
                            m.F2710 = Vfp.N( m.FHmot * fdgp );
                    }
                    else
                    {
                        var ost = naks.Where( m => Zn( m.F2702 ) != "M" && m.F2703 != 100 ).ToList();
                        foreach (Modul m in ost)
                        {
                            m.F2710 = Vfp.N( m.F2707 == 0 ? m.F2706h * m.F2706h * m.F2705h * 6.16 * fdgp : m.F2706h * m.F2707h * m.F2705h * 7.85 * fdgp );
                            m.FHmot = m.F2710;
                        }
                        x.F1929 = Vfp.N( x.F1929 + ost.Sum( m => m.F2710 ) );
                    }

                    // zaokrouhleni (mimo kruh valcovany hladky - Vitkovice)
                    if (fde01 != "36")
                    {
                        x.F1927 = HmotnostZaokrouhli( x.F1927 );
                        x.F1929 = HmotnostZaokrouhli( x.F1929 );
                        // VFP: METIS zaokrouhleni F1928 - ZDAS ne
                    }

                    if (ni == 1)
                    {
                        ahm[ 0 ] = x.F1926;
                        ahm[ 1 ] = x.F1927;
                        ahm[ 2 ] = x.F1928;
                        ahm[ 3 ] = x.F1929;
                    }
                    else
                    {
                        // pri druhem pruchodu se prepocitava jen F1927
                        x.F1926 = ahm[ 0 ];
                        x.F1928 = ahm[ 2 ];
                        x.F1929 = ahm[ 3 ];
                    }
                }
            }
            catch (Exception ex)
            {
                xret = -1;
                Zprava( "-- Zpráva o chybě - hmotnost --\n\nChyba :   " + ex.Message );
            }
            return xret;
        }

        /// <summary>
        /// VFP VME19_A_HMOTNO_ROUND: 100-500 na 5, 500-1000 na 10, 1000-5000 na 50, 5000-10000 na 100, nad 10000 na 500
        /// <br>VFP mezera: presne 5001 se nezaokrouhluje</br>
        /// </summary>
        public static int HmotnostZaokrouhli(int ng)
        {
            if (ng > 100 && ng < 501)
                return Round5( ng );
            if (ng > 500 && ng < 1001)
                return Vfp.N( ng / 10.0 ) * 10;
            if (ng > 1000 && ng < 5001)
                return 10 * Round5( ng / 10.0 );
            if (ng > 5001 && ng < 10001)
                return Vfp.N( ng / 100.0 ) * 100;
            if (ng > 10000)
                return 100 * Round5( ng / 100.0 );
            return ng;
        }

        #endregion

        #region <<< Tvarova kontrola (VFP VME19_A_ROZMERY_OK, A_POMERY, vyklib Vyk_Zebrik) >>>

        /// <summary>
        /// VFP VME19_A_ROZMERY_OK: tvarova kontrola pomeru rozmeru (kotouce 14-17/19/41 - dira DERTRN, H/D; pouzdro / krouzek - zebrik)
        /// <br>muze upravit kovane rozmery (dira, delka); navrat: typ vykovku (2 znaky jako DDE.FDE01, napr. " 9"),
        /// jiny nez Tmx.FDE01 = navrzena zmena tvaru (uzivatel potvrdil), "!" = nevyhovelo / zmena odmitnuta / chyba</br>
        /// </summary>
        public string RozmeryOk()
        {
            var x = Tmx;
            string xret = Klic2( x.FDE01 ), ctyp = xret;
            List<Modul> mods = Moduly.Where( m => !m.FNakovek ).ToList();
            x.F40X = Vfp.N( R2( mods.Sum( m => m.FLk ) ) );
            x.FDad = 0;
            x.FAX = x.FDX = x.FLX = 0;
            // prumer a delka jen u jedineho modulu
            if (mods.Count == 1)
            {
                x.FAX = mods[ 0 ].FAk;
                x.FLX = mods[ 0 ].FLk;
            }
            // dira prvniho modulu
            x.FDX = mods.Count > 0 ? mods[ 0 ].FDk : 0;
            if (Hrubovna)
                return xret;

            try
            {
                for (int nStep = 1; nStep <= 7; nStep++)
                {
                    string fde01 = Klic2( Tmx.FDE01 );
                    if (fde01 == "16" || fde01 == "17" || fde01 == "19")
                    {
                        if (fde01 == "16")
                        {
                            // kotouc derovany - minimalni dira
                            ctyp = Pomery( "1" );
                            if (!VfpRovno( fde01, ctyp ))
                                break;
                        }
                        // DERTRN
                        if (!PomeryDertrn())
                        {
                            ctyp = "!";
                            break;
                        }
                        if (VfpObs( fde01, "16-17" ))
                        {
                            // kotouc - kontrola tloustky steny
                            ctyp = Pomery( "3", nStep );
                            if (Prazdny( ctyp ))
                                continue;
                        }
                    }

                    if (VfpObs( fde01, "14-15-16-17-41" ))
                    {
                        // kontrola pomeru H/D
                        ctyp = Pomery( "4", nStep, ctyp );
                        if (Prazdny( ctyp ))
                            continue;
                        break;
                    }
                    if (VfpObs( fde01, " 9-12" ))
                    {
                        // pouzdro, krouzek
                        if (VfpObs( fde01, " 9" ))
                        {
                            ctyp = Pomery( "1" );       // VFP xScript('VME19_A_POMERY','1',ctyp) - ctyp jde do nstep, PCOUNT() = 2
                            if (!VfpRovno( fde01, ctyp ))
                                break;
                        }
                        int noblast = Zebrik( out ZebrikMeze z );
                        // VFP ZDAS (ne JISDME): kurzor Zebrik_vme neexistuje -> oblasti 7 - 10 koncily chybou; zde hodnoty radku ZEBRIK
                        ZebrikMeze Zb() => z ?? throw new InvalidOperationException( "Nenalezen žebřík pro normu " + Tmx.FDH05 );
                        bool opakovat = false;
                        switch (noblast)
                        {
                            case 1:
                                ctyp = "12";        // krouzek
                                break;
                            case 2:
                                ctyp = Otazka( "Kovat jako pouzdro ?\n\n(Ne = kroužek)" ) ? " 9" : "12";
                                break;
                            case 3:
                            case 4:
                                ctyp = " 9";        // pouzdro
                                break;
                            case 5:
                                ctyp = "!";
                                Zprava( "- CHYBA -\nPomer H/D mimo povolenou mez,\nzvolte jiný tvar!" );
                                break;
                            case 6:
                                ctyp = "16";        // kotouc okovany derovany
                                break;
                            case 7:
                            {
                                int nx = nStep == 1 ? Round5( x.FAX * Zb().A2 ) : x.FLX + 5;
                                foreach (Modul m in Moduly.Where( m => !m.FNakovek ))
                                    m.FLk = nx;
                                x.FLX = nx;
                                opakovat = true;
                                break;
                            }
                            case 8:
                            case 10:
                            {
                                ctyp = " 9";        // pouzdro
                                int nx = x.FAX - 2 * Round5( x.FAX * Zb().E1 );
                                foreach (Modul m in Moduly.Where( m => !m.FNakovek ))
                                    m.FDk = nx;
                                x.FDX = nx;
                                if (noblast == 10)
                                    ctyp = Otazka( "Kovat jako pouzdro ?\n\n(Ne = kroužek)" ) ? " 9" : "12";
                                break;
                            }
                            case 9:
                            {
                                ctyp = "12";        // krouzek
                                int nx = x.FAX - 2 * Round5( x.FAX * Zb().A1 );
                                foreach (Modul m in Moduly.Where( m => !m.FNakovek ))
                                    m.FDk = nx;
                                x.FDX = nx;
                                break;
                            }
                        }
                        if (opakovat)
                            continue;
                    }
                    break;
                }
            }
            catch (Exception ex)
            {
                xret = "!";
                Zprava( "-- Zpráva o chybě --\n\nChyba :   " + ex.Message );
                ctyp = "!";
            }

            if (!VfpRovno( Klic2( Tmx.FDE01 ), ctyp ))
            {
                if (!VfpRovno( ctyp, "!" ))
                {
                    DataRow r = Radek( "VYK_RDDE", "SELECT ftext2 FROM dde WHERE fde01 = @k", P( "k", Klic2( ctyp ) ), false );
                    if (!Otazka( "Rozměry výkovku nevyhověly tvarové kontrole.\nZměnit tvar na:\n\n " + Sn( r, "ftext2" ) ))
                        ctyp = "!";
                }
                xret = ctyp;
            }
            return xret;
        }

        /// <summary>
        /// VFP VME19_A_POMERY: kontroly pomeru - par '1' minimalni dira (DDB.FDB07), '3' tloustka steny D/Da (DDB.FDB05 / 06), '4' pomer H/D (DDB.FDB03 / 04)
        /// <br>par '2' viz <see cref="PomeryDertrn"/> (zde vraci "T" / "")</br>
        /// <br>krok = VFP nStep; fde01 = VFP cfde01 (null = nezadano -> Tmx.FDE01); navrat typ (2 znaky), "" = prepocitat znovu, "!" = chyba; hrubovna "  "</br>
        /// </summary>
        public string Pomery(string par, int krok = 0, string fde01 = null)
        {
            var x = Tmx;
            if (Hrubovna)
                return "  ";
            string k = Klic2( x.FDE01 );
            string xret = "  ";
            switch (par)
            {
                case "1":
                {
                    // minimalni dira
                    xret = fde01 ?? k;
                    DataRow r = Ddb();
                    if (r != null && x.FDX < I( r, "fdb07" ))
                    {
                        if (k == "16")
                            xret = "14";        // kotouc derovany -> nederovany
                        else if (k == "41")
                            xret = "39";        // Vitkovice derovany (paleny) -> plny
                        else if (k == " 9")
                            xret = "16";        // pouzdro -> kotouc derovany
                    }
                    break;
                }
                case "2":
                    return PomeryDertrn() ? "T" : "";
                case "3":
                {
                    // tloustka steny D/Da
                    xret = fde01 ?? k;
                    DataRow r = Ddb();
                    if (r == null)
                    {
                        Zprava( "- POZOR -\nNorma: " + x.FDH05 + "\nnenalezena v DDB.DBF (DERTRN)" );
                        xret = "!";
                        break;
                    }
                    int fdb05 = I( r, "fdb05" ), fdb06 = I( r, "fdb06" );
                    double np = Podil( x.FAX, x.FDX );
                    if (np < fdb06)
                    {
                        // dira prilis velka - zmensi a prepocte
                        double nx = Podil( x.FAX, fdb06 );
                        foreach (Modul m in Moduly)
                            m.FDk = Vfp.N( nx );
                        x.FDX = Vfp.N( nx );
                        xret = "";
                    }
                    else if (np > fdb05)
                    {
                        if (krok == 1 || x.FDad == 0)
                        {
                            int ni = Otazka( "Poměr D/Da > " + fdb05 + "\n\nZrušit díru ?\n\n(Ne = ponechat)" ) ? 1 : 2;
                            x.FDad = ni;
                            if (ni == 1)
                            {
                                // kotouc nederovany
                                x.FDX = 0;
                                x.F05H = 0;
                                foreach (Modul m in Moduly)
                                    m.FDc = m.FDk = 0;
                                xret = "14";
                            }
                            else
                                xret = k;
                        }
                    }
                    break;
                }
                case "4":
                {
                    // pomer H/D
                    xret = fde01 ?? k;
                    DataRow r = Ddb();
                    if (r == null)
                    {
                        xret = "";
                        break;
                    }
                    double fdb03 = D( r, "fdb03" ), fdb04 = D( r, "fdb04" );
                    int fln = Moduly.Where( m => m.FNakovek && ZnakV( m.F2702, "NTZz" ) && m.F2703 == 100 ).Sum( m => m.F2705 );
                    double nL = x.FLX + fln;
                    double nP = Podil( nL, x.FAX );
                    if (nP < fdb04)
                    {
                        // VFP: IF tmx.fde01 = '14-16-41' (zmena okovany -> neokovany) nikdy neplati - prodlouzi delku
                        int nx = krok == 1 ? Round5( x.FAX * fdb04 ) : x.FLX + 5;
                        foreach (Modul m in Moduly.Where( m => !m.FNakovek ))
                            m.FLk = nx;
                        x.FLX = nx;
                    }
                    else if (nP > fdb03)
                    {
                        int ni = nP <= 1
                            ? (Otazka( "Poměr H/D > " + fdb03.ToString( "0.00", CultureInfo.InvariantCulture ) + "\n\nZměnit tvar ?\n\n(Ne = ponechat)" ) ? 1 : 2)
                            : 1;
                        xret = ni == 1 ? " 1" : k;      // hridel
                    }
                    break;
                }
            }
            return xret;
        }

        /// <summary>
        /// VFP VME19_A_POMERY '2' (VY1_DaNizsi): kovana dira podle DERTRN (DDC) - nastavi FDk / FDtp / FDtm vsem modulum (i nakovkum) a Tmx.FDX
        /// </summary>
        public bool PomeryDertrn()
        {
            var x = Tmx;
            DataRow r = Radek( "VYK_DDC", "SELECT TOP 1 * FROM ddc WHERE fdc01 = @n AND fdc02 <= @d ORDER BY fdc02 DESC",
                P( "n", (x.FDH05 ?? "").Trim(), "d", x.FDX ), true );
            if (r == null)
            {
                Zprava( "- POZOR -\nNorma: " + x.FDH05 + "\nnenalezena v DDC.DBF (DERTRN)" );
                return false;
            }
            foreach (Modul m in Moduly)
            {
                m.FDk = I( r, "fdc03" );
                m.FDtp = R1( D( r, "fdc04" ) );
                m.FDtm = R1( D( r, "fdc05" ) );
            }
            x.FDX = I( r, "fdc03" );
            return true;
        }

        DataRow Ddb() => Radek( "VYK_DDB", "SELECT * FROM ddb WHERE fdb01 = @n AND fdb02 = @t",
            P( "n", (Tmx.FDH05 ?? "").Trim(), "t", Klic2( Tmx.FDE01 ) ), true );

        /// <summary> radek tabulky ZEBRIK (meze oblasti diagramu) </summary>
        sealed class ZebrikMeze
        {
            public double A1, A2, B1, B2, C1, C2, D1, D2, E1, E2, F1, F2, G1, G2, H1, H2, I1, I2, J1, J2, K1, K2;
        }

        /// <summary>
        /// VFP vyklib.prg Vyk_Zebrik: oblast diagramu (1 - 10) pro bod [s/d, h/d] v log. souradnicich; norma = Tmx.FDH05
        /// <br>1 krouzek, 2 krouzek / pouzdro, 3 pouzdro, 4 kotel, 5 mimo mez, 6 kotouc okovany derovany, 7 - 10 uprava rozmeru</br>
        /// </summary>
        public int Zebrik() => Zebrik( out _ );

        int Zebrik(out ZebrikMeze z)
        {
            var x = Tmx;
            double nd = x.FAX, ns = (x.FAX - x.FDX) * .5;
            int fln = Moduly.Where( m => m.FNakovek && ZnakV( m.F2702, "NTZz" ) && m.F2703 == 100 ).Sum( m => m.F2705 );
            double nh = x.FLX + fln;
            DataRow r = Radek( "VYK_ZEB", "SELECT * FROM zebrik WHERE norma = @n", P( "n", (x.FDH05 ?? "").Trim() ), true );
            z = null;
            if (r == null)
                return 10;      // VFP: INDEXSEEK neuspesny - vsechny oblasti .F.
            z = new ZebrikMeze
            {
                A1 = D( r, "a1" ), A2 = D( r, "a2" ), B1 = D( r, "b1" ), B2 = D( r, "b2" ), C1 = D( r, "c1" ), C2 = D( r, "c2" ),
                D1 = D( r, "d1" ), D2 = D( r, "d2" ), E1 = D( r, "e1" ), E2 = D( r, "e2" ), F1 = D( r, "f1" ), F2 = D( r, "f2" ),
                G1 = D( r, "g1" ), G2 = D( r, "g2" ), H1 = D( r, "h1" ), H2 = D( r, "h2" ), I1 = D( r, "i1" ), I2 = D( r, "i2" ),
                J1 = D( r, "j1" ), J2 = D( r, "j2" ), K1 = D( r, "k1" ), K2 = D( r, "k2" )
            };
            var b = z;
            double px = VfpLog( Podil( ns, nd ) ), py = VfpLog( Podil( nh, nd ) );
            double L(double v) => VfpLog( v );
            bool Pol(double x1, double y1, double x2, double y2, double x3, double y3) => Polorovina( L( x1 ), L( y1 ), L( x2 ), L( y2 ), x3, y3, px, py );
            bool PolB(double x1, double y1, double x2, double y2, double x3, double y3) => Polorovina( L( x1 ), L( y1 ), L( x2 ), L( y2 ), L( x3 ), L( y3 ), px, py );

            // xKrouzky - 4-uhelnik ABCD
            if (Ctyruh( L( b.A1 ), L( b.A2 ), L( b.B1 ), L( b.B2 ), L( b.C1 ), L( b.C2 ), L( b.D1 ), L( b.D2 ), px, py ))
                return 1;
            // xKrFutro - 3-uhelnik CEF nebo 4-uhelnik KCEF
            bool krFutro = L( b.C1 ) == L( b.K1 ) && L( b.C2 ) == L( b.K2 )
                ? Trojuh( L( b.C1 ), L( b.C2 ), L( b.E1 ), L( b.E2 ), L( b.F1 ), L( b.F2 ), px, py )
                : Ctyruh( L( b.K1 ), L( b.K2 ), L( b.C1 ), L( b.C2 ), L( b.E1 ), L( b.E2 ), L( b.F1 ), L( b.F2 ), px, py );
            if (krFutro)
                return 2;
            // xPouzdra - FCHG
            if (Ctyruh( L( b.F1 ), L( b.F2 ), L( b.C1 ), L( b.C2 ), L( b.H1 ), L( b.H2 ), L( b.G1 ), L( b.G2 ), px, py ))
                return 3;
            // xKotle - GHIJ
            if (Ctyruh( L( b.G1 ), L( b.G2 ), L( b.H1 ), L( b.H2 ), L( b.I1 ), L( b.I2 ), L( b.J1 ), L( b.J2 ), px, py ))
                return 4;
            // xPetka
            double z1 = Math.Max( Math.Max( L( 2 * b.I1 ), L( 2 * b.H1 ) ), Math.Max( Math.Max( L( 2 * b.C1 ), L( 2 * b.B1 ) ), L( 2 * b.K1 ) ) );
            double z2 = Math.Max( L( 2 * b.J2 ), L( 2 * b.I2 ) );
            if ((Pol( b.C1, b.C2, b.K1, b.K2, z1, z2 ) || Pol( b.K1, b.K2, b.H1, b.H2, z1, z2 )
                 || Pol( b.H1, b.H2, b.I1, b.I2, z1, z2 ) || Pol( b.I1, b.I2, b.J1, b.J2, z1, z2 ))
                && PolB( b.F1, b.F2, b.C1, b.C2, b.H1, b.H2 ))
                return 5;
            // xSestka
            if (PolB( b.A1, b.A2, b.B1, b.B2, b.C1, b.C2 ) && PolB( b.C1, b.C2, b.F1, b.F2, b.B1, b.B2 )
                && PolB( b.B1, b.B2, b.C1, b.C2, 2 * b.C1, b.C2 ))
                return 6;
            // xSedma
            if (PolB( b.A1, b.A2, b.B1, b.B2, b.A1, b.A2 / 2 ))
                return 7;
            // xOsma
            if (PolB( b.F1, b.F2, b.C1, b.C2, b.G1, b.G2 ) && PolB( b.F1, b.F2, b.J1, b.J2, b.J1 / 2, b.J2 )
                && PolB( b.I1, b.I2, b.J1, b.J2, b.G1, b.G2 ))
                return 8;
            // xDevina
            if (PolB( b.A1, b.A2, b.B1, b.B2, b.D1, b.D2 ) && PolB( b.A1, b.A2, b.D1, b.D2, b.A1 / 2, b.A2 )
                && PolB( b.D1, b.D2, b.D1 * 2, b.D2, b.A1, b.A2 ))
                return 9;
            return 10;
        }

        /// <summary> VFP xCtyruh: bod v 4-uhelniku ABCD </summary>
        static bool Ctyruh(double a1, double a2, double b1, double b2, double c1, double c2, double d1, double d2, double nx, double ny)
            => Polorovina( a1, a2, b1, b2, c1, c2, nx, ny ) && Polorovina( b1, b2, c1, c2, d1, d2, nx, ny )
               && Polorovina( c1, c2, d1, d2, a1, a2, nx, ny ) && Polorovina( d1, d2, a1, a2, b1, b2, nx, ny );

        /// <summary> VFP xTrojuh: bod v 3-uhelniku ABC </summary>
        static bool Trojuh(double a1, double a2, double b1, double b2, double c1, double c2, double nx, double ny)
            => Polorovina( a1, a2, b1, b2, c1, c2, nx, ny ) && Polorovina( b1, b2, c1, c2, a1, a2, nx, ny ) && Polorovina( c1, c2, a1, a2, b1, b2, nx, ny );

        /// <summary> VFP xPolorovina: bod [nx, ny] lezi v polorovine hranicni primky AB, ve ktere lezi bod C (C na primce = .F.) </summary>
        static bool Polorovina(double x1, double y1, double x2, double y2, double x3, double y3, double nx, double ny)
        {
            if (x1 == x2 && y1 == y2)
                return true;        // obl. 5, kdyz body C a K jsou totozne
            if (x1 == x2)
            {
                // rovnobezka s osou y
                if (x3 > x1)
                    return nx >= x1;
                if (x3 < x1)
                    return nx <= x1;
                return false;
            }
            if (y1 == y2)
            {
                // rovnobezka s osou x
                if (y3 > y1)
                    return ny >= y1;
                if (y3 < y1)
                    return ny <= y1;
                return false;
            }
            // obecna primka y = a*x + b
            double na = (y1 - y2) / (x1 - x2);
            double nb = y1 - x1 * na;
            if (y3 > na * x3 + nb)
                return ny >= na * nx + nb;
            if (y3 < na * x3 + nb)
                return ny <= na * nx + nb;
            return false;
        }

        #endregion

        #region <<< Pomocne (VFP semantika) >>>

        /// <summary> klic char(2) zarovnany vpravo jako DDE.FDE01 / FSKUP / FDG01 (' 1', ' 9', '12') - funguje pro orezany i neorezany tvar </summary>
        public static string Klic2(string s) => (s ?? "").Trim().PadLeft( 2 );

        /// <summary> VFP '=' pri SET EXACT OFF: porovnani konci koncem praveho retezce (prazdny pravy = .T.) </summary>
        static bool VfpRovno(string a, string b)
        {
            a = a ?? "";
            b = b ?? "";
            return a.Length >= b.Length && string.CompareOrdinal( a, 0, b, 0, b.Length ) == 0;
        }

        /// <summary> VFP a $ b (prazdny a je v kazdem retezci) </summary>
        static bool VfpObs(string a, string b) => (b ?? "").Contains( a ?? "" );

        /// <summary> hodnota pole C(1): prazdne pole = mezera (VFP ' ' $ 'AC' = .F.) </summary>
        static string Zn(string pole) => string.IsNullOrEmpty( pole ) ? " " : pole.Substring( 0, 1 );

        /// <summary> VFP pole_c1 $ mnozina </summary>
        static bool ZnakV(string pole, string mnozina) => mnozina.Contains( Zn( pole ) );

        static bool Prazdny(string s) => string.IsNullOrWhiteSpace( s );

        /// <summary> VFP xRound5 (libcast.prg): zaokrouhli na cele, posledni cislice 0-2 -> 0, 3-7 -> 5, 8-9 -> 10 </summary>
        public static int Round5(double x)
        {
            int n = Vfp.N( x );
            int desitky = n / 10 * 10;      // VFP INT(n/10)*10 - oriznuti k nule
            int posledni = Math.Abs( n % 10 );
            return posledni <= 2 ? desitky : posledni <= 7 ? desitky + 5 : desitky + 10;
        }

        /// <summary> zapis do sloupce N(n,1) </summary>
        static double R1(double x) => Vfp.Round( x, 1 );

        /// <summary> zapis do sloupce N(n,2) </summary>
        static double R2(double x) => Vfp.Round( x, 2 );

        /// <summary> VFP deleni - deleni nulou je chyba (zachyti ji Try daneho vypoctu jako ve VFP) </summary>
        static double Podil(double a, double b)
        {
            if (b == 0)
                throw new DivideByZeroException( "Dělení nulou." );
            return a / b;
        }

        /// <summary> VFP LOG - nekladny argument je chyba </summary>
        static double VfpLog(double x)
        {
            if (x <= 0)
                throw new ArgumentException( "Neplatný argument funkce LOG()." );
            return Math.Log( x );
        }

        static Dictionary<string, object> P(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2)
                d[ (string)kv[ i ] ] = kv[ i + 1 ];
            return d;
        }

        /// <summary> prvni radek dotazu (null = zadny); chyba SQL: vyjimka = true -> vyjimka (zachyti Try vypoctu), jinak null </summary>
        static DataRow Radek(string tabulka, string sql, Dictionary<string, object> par, bool vyjimka)
        {
            DataTable t = Dotaz( tabulka, sql, par );
            if (t == null)
            {
                if (vyjimka)
                    throw new InvalidOperationException( "SQL chyba: " + sql );
                return null;
            }
            return t.Rows.Count > 0 ? t.Rows[ 0 ] : null;
        }

        static string Sn(DataRow r, string sloupec) => r == null ? "" : S( r, sloupec );

        #endregion
    }
}
