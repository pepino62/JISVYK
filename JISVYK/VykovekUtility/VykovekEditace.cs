using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace JISVYK.VykovekUtility
{
    /// <summary> akce s modulem (VFP VME19_MODUL pctyp) </summary>
    public enum AkceModulu
    {
        /// <summary> '1' pridat za vybrany modul (bez vyberu za posledni modul) </summary>
        Pridat = 1,
        /// <summary> '2' vlozit pred vybrany modul </summary>
        Vlozit = 2,
        /// <summary> '3' oprava vybraneho modulu / nakovku </summary>
        Opravit = 3,
        /// <summary> '4' nakovek vlevo / nahore </summary>
        NakovekVlevo = 4,
        /// <summary> '5' nakovek vpravo / dole </summary>
        NakovekVpravo = 5
    }

    /// <summary> polozka ciselniku (combo) </summary>
    public class Polozka
    {
        public string Kod { get; set; } = "";
        public string Text { get; set; } = "";
        /// <summary> doplnek (DDD.FDD03 typ, TA1.FCODE ...) </summary>
        public string Doplnek { get; set; } = "";
        public override string ToString() => Text;
    }

    /// <summary>
    /// editace vykovku v pameti (VFP VME19_MODUL*, VME19_VALID_*) - ulozeni do DB je samostatny krok (VME19_SAVE)
    /// <br>moduly se pridavaji az po potvrzeni dialogu (VFP vlozi prazdny radek do tmv a pri Esc jej smaze - VME19_MODUL_CLEAN)</br>
    /// </summary>
    public partial class Vykovek
    {
        /// <summary> vykovek byl od nacteni zmenen (neulozene zmeny) </summary>
        public bool Zmeneno { get; set; }

        #region <<< Pocty modulu (VFP VME19_MODUL_COUNT) >>>

        public int PocetModulu => Moduly.Count( m => !m.FNakovek );
        public int PocetNakovku => Moduly.Count( m => m.FNakovek );
        /// <summary> nakovky vlevo / nahore (F2701 1, 3) </summary>
        public int PocetNakovkuVlevo => Moduly.Count( m => m.FNakovek && (m.F2701 == 1 || m.F2701 == 3) );
        /// <summary> nakovky vpravo / dole (F2701 2, 4) </summary>
        public int PocetNakovkuVpravo => Moduly.Count( m => m.FNakovek && (m.F2701 == 2 || m.F2701 == 4) );

        #endregion

        #region <<< Dostupnost akci (VFP VME19_CNT002 / CNT006 fvisible) >>>

        public bool LzePridatModul => Tmx.FDF01.Length > 0 && Tmx.FPocMod > PocetModulu;
        public bool LzeVlozitModul => Tmx.FDE01.Length > 0 && Moduly.Count > 0 && Tmx.FPocMod > PocetModulu;
        public bool LzeSmazatModul => Moduly.Count > 0;
        /// <summary> VFP: tmx.fdf01='90' .Or. (fde01, fdh02, modul, nakovku vlevo &lt; fpocnak/2, fisvypocet) </summary>
        public bool LzeNakovekVlevo => Tmx.FDF01 == "90"
            || (Tmx.FDE01.Length > 0 && Tmx.FDH02.Length > 0 && PocetModulu > 0 && PocetNakovkuVlevo < Tmx.FPocNak / 2.0 && Tmx.FIsVypocet.Length > 0);
        public bool LzeNakovekVpravo => Tmx.FDE01.Length > 0 && Tmx.FDH02.Length > 0 && PocetModulu > 0
            && PocetNakovkuVpravo < Tmx.FPocNak / 2.0 && Tmx.FIsVypocet.Length > 0;
        /// <summary> tlacitko vypocet (VME19_CMD008) </summary>
        public bool LzeVypocet => Moduly.Count > 0 && Tmx.FDE01.Length > 0 && (Tmx.FDH02.Length > 0 || Tmx.FVicekus == "A");
        /// <summary> norma (VME19_CBO030): skupina norem, ne vicekus </summary>
        public bool LzeNorma => Tmx.FDH01.Length > 0 && Tmx.FVicekus != "A" && Tmx.F1829 != "A";
        /// <summary> rucni PTZ (VME19_TXT011) </summary>
        public bool LzePtzRucne => (Tmx.FDH02.Length > 0 && Tmx.FIsPtz == "R") || (Tmx.F1829 == "A" && Tmx.FIsPtz == "R") || Tmx.FDF01 == "90";
        /// <summary> jako vicekus (VME19_CBO032): jen k BC se zakazkou vicekusu (d2.f250) </summary>
        public bool LzeVicekus => Tmx.FDF01.Length > 0 && Hlavicka.F201.Length > 0 && Hlavicka.F250.Length > 0;
        /// <summary> hmotnosti kovana / spotrebni / nakovku - rucne u tvaru 90 (VME19_CNT005) </summary>
        public bool LzeHmotnosti => Tmx.FDH02.Length > 0 || Tmx.FDF01 == "90";
        /// <summary> rucni tolerance (VME19_CHK013) </summary>
        public bool LzeTolerance => Tmx.FIsVypocet.Length > 0;

        #endregion

        #region <<< Pridani / vlozeni / oprava modulu (VFP VME19_MODUL) >>>

        /// <summary> docasny klic noveho modulu - skutecny klic DDK.FDK02 se generuje pri ulozeni </summary>
        static int pocitadloKlicu;
        static string NovyKlic() => "#" + (++pocitadloKlicu).ToString( "0000" );
        /// <summary> klic modulu jeste neni v databazi </summary>
        public static bool JeNovyKlic(string klic) => (klic ?? "").StartsWith( "#" );

        /// <summary> rozpracovany modul (dialog) a misto vlozeni </summary>
        public class NavrhModulu
        {
            public AkceModulu Akce { get; set; }
            /// <summary> upravovana kopie (nova nebo kopie existujiciho modulu) </summary>
            public Modul Modul { get; set; }
            /// <summary> puvodni modul pri oprave (pro VFP nchange - porovnani s Moduly) </summary>
            public Modul Puvodni { get; set; }
            /// <summary> index vlozeni do Moduly (pri oprave index opravovaneho modulu) </summary>
            public int Index { get; set; }
            /// <summary> VFP tmq1.flistmod - sestava tvaru bez opravovaneho modulu </summary>
            public string ListMod { get; set; } = "";
            /// <summary> VFP tmq1.fdd12 - povolene tvary pri oprave (DDD.FDD12) </summary>
            public string Fdd12 { get; set; } = "";
        }

        /// <summary>
        /// VFP VME19_MODUL: pripravi novy modul / nakovek nebo kopii opravovaneho; vybrany = modul vybraneho sloupce mrizky (muze byt null)
        /// <br>null = akci nelze provest (zprava pres <see cref="Zprava"/>, u opravy bez vyberu jen pri zprava = true)</br>
        /// </summary>
        public NavrhModulu PripravModul(AkceModulu akce, Modul vybrany, bool zprava = true)
        {
            int iVyb = vybrany == null ? -1 : Moduly.IndexOf( vybrany );
            var n = new NavrhModulu { Akce = akce };
            int nfdk = 0;
            string crucne = Tmx.FDF01 == "90" ? "R" : "A";

            if (Moduly.Count == 0 && akce == AkceModulu.Pridat)
                n.Index = 0;
            else if (iVyb < 0 && akce == AkceModulu.Vlozit)
            {
                Zprava( "Napozicujte se sloupec (modul), před který provést vložení." );
                return null;
            }
            else if (iVyb < 0 && akce == AkceModulu.Opravit)
            {
                if (zprava)
                    Zprava( "Napozicujte se sloupec (modul), který chcete opravit." );
                return null;
            }
            else if (iVyb >= 0 && akce == AkceModulu.Vlozit && vybrany.FNakovek && (vybrany.F2701 == 1 || vybrany.F2701 == 3))
            {
                Zprava( "Před nákovek nelze vkládat moduly." );
                return null;
            }
            else if (iVyb >= 0 && akce == AkceModulu.Pridat && vybrany.FNakovek && (vybrany.F2701 == 2 || vybrany.F2701 == 4))
            {
                Zprava( "Za nákovek nelze vkládat moduly." );
                return null;
            }
            else if (akce == AkceModulu.Pridat && iVyb >= 0)
            {
                nfdk = vybrany.FDc;            // vlozit za vybrany
                n.Index = iVyb + 1;
            }
            else if (akce == AkceModulu.Pridat)
            {
                // za posledni modul - nakovky vpravo preskocit (VFP SKIP -1 / -2 podle F2701 = 4)
                int i = Moduly.Count - 1;
                if (Moduly[ i ].FNakovek)
                    i -= Moduly[ i ].F2701 == 4 ? 2 : 1;
                i = Math.Max( i, 0 );          // VFP SKIP pred BOF zustava na prvnim zaznamu
                nfdk = Moduly[ i ].FDc;
                n.Index = i + 1;
            }
            else if (akce == AkceModulu.Vlozit)
            {
                nfdk = vybrany.FDc;
                n.Index = iVyb;
            }
            else if (akce == AkceModulu.Opravit)
                n.Index = iVyb;
            else if (akce == AkceModulu.NakovekVlevo)
            {
                if (Moduly.Count == 0)
                    return null;
                Modul prvni = Moduly[ 0 ];
                string cfdd01, ctextmod;
                int cislo;
                if (prvni.FNakovek)
                {
                    Modul druhy = Moduly.Count > 1 ? Moduly[ 1 ] : new Modul();
                    cfdd01 = druhy.FDD01;
                    ctextmod = druhy.FTextMod;
                    cislo = 3;
                    crucne = prvni.FNRucne;
                }
                else
                {
                    cfdd01 = prvni.FDD01;
                    ctextmod = prvni.FTextMod;
                    cislo = 1;
                }
                int f2706, f2707;
                if (prvni.FNakovek)
                {
                    f2706 = prvni.FAk;
                    f2707 = prvni.FBk;
                }
                else if (cfdd01 == "R")
                {
                    f2706 = prvni.FBk;      // kuzel <
                    f2707 = 0;
                }
                else
                {
                    f2706 = prvni.FAk;
                    f2707 = cfdd01 == "B" ? prvni.FBk : 0;
                }
                n.Index = 0;
                n.Modul = NovyNakovek( cfdd01, ctextmod, cislo, prvni.FDk, f2706, f2707, crucne );
                return n;
            }
            else if (akce == AkceModulu.NakovekVpravo)
            {
                if (Moduly.Count == 0)
                    return null;
                Modul posledni = Moduly[ Moduly.Count - 1 ];
                string ctextmod;
                int cislo;
                if (posledni.FNakovek)
                {
                    Modul predposledni = Moduly.Count > 1 ? Moduly[ Moduly.Count - 2 ] : posledni;
                    ctextmod = predposledni.FTextMod;
                    cislo = 4;
                    crucne = posledni.FNRucne;
                }
                else
                {
                    ctextmod = posledni.FTextMod;
                    cislo = 2;
                }
                string cfdd01 = posledni.FDD01;     // VFP: cfdd01 = tmv.fdd01 az po navratu na posledni zaznam
                int f2706, f2707;
                if (posledni.FNakovek)
                {
                    f2706 = posledni.FAk;
                    f2707 = posledni.FBk;
                }
                else if ("CPQ".Contains( cfdd01 ) && cfdd01.Length > 0)
                {
                    f2706 = posledni.FBk;   // kuzel >
                    f2707 = 0;
                }
                else
                {
                    f2706 = posledni.FAk;
                    f2707 = posledni.FBk;
                }
                n.Index = Moduly.Count;
                n.Modul = NovyNakovek( cfdd01, ctextmod, cislo, posledni.FDk, f2706, f2707, crucne );
                return n;
            }

            Tmx.FModify = akce == AkceModulu.Opravit;
            if (akce == AkceModulu.Opravit)
            {
                n.Puvodni = vybrany;
                n.Modul = vybrany.Kopie();
                // VFP VME19_1_TMQ: sestava bez opravovaneho tvaru + povolene tvary DDD.FDD12
                string lm = Tmx.FListMod ?? "";
                int p = vybrany.FDD01.Length > 0 ? lm.IndexOf( vybrany.FDD01, StringComparison.Ordinal ) : -1;
                n.ListMod = p < 0 ? lm : lm.Remove( p, 1 );
                n.Fdd12 = TvarDDD( vybrany.FDD01 )?.Fdd12 ?? "";
                return n;
            }

            // novy modul: prvni tvar ze zatrideni, delkovy pridavek z DDD.FDD08 (2. znak? VFP LEFT(fdd08,1))
            string tvar = (Tmx.FModuly ?? "").Length > 0 ? Tmx.FModuly.Substring( 0, 1 ) : "";
            string fdd08 = TvarDDD( tvar )?.Fdd08 ?? "";
            n.ListMod = Tmx.FListMod ?? "";
            n.Modul = new Modul
            {
                FKey = NovyKlic(),
                FOsa = Tmx.FOsa,
                FDD01 = tvar,
                FTollX = fdd08.Length > 0 ? fdd08.Substring( 0, 1 ) : "",
                FDc = nfdk
            };
            return n;
        }

        Modul NovyNakovek(string cfdd01, string ctextmod, int cislo, int nfdk, int f2706, int f2707, string crucne)
            => new Modul
            {
                FKey = NovyKlic(),
                FOsa = Tmx.FOsa,
                FDD01 = cfdd01,
                FTollX = "",
                FNakovek = true,
                F2701 = cislo,
                FTextMod = ctextmod,
                FDk = nfdk,
                F2706 = f2706,
                F2707 = f2707,
                FAc = f2706,
                FBc = f2707,
                FNRucne = crucne
            };

        /// <summary> zapise navrh do Moduly (novy vlozi na Index, oprava nahradi puvodni) a precisluje FSort </summary>
        void ZapisNavrh(NavrhModulu n)
        {
            if (n.Puvodni != null)
            {
                int i = Moduly.IndexOf( n.Puvodni );
                if (i >= 0)
                    Moduly[ i ] = n.Modul;
                else
                    Moduly.Insert( Math.Min( n.Index, Moduly.Count ), n.Modul );
            }
            else
                Moduly.Insert( Math.Min( Math.Max( n.Index, 0 ), Moduly.Count ), n.Modul );
            Precislovat();
        }

        /// <summary> FSort 001, 002 ... podle poradi v Moduly </summary>
        void Precislovat()
        {
            for (int i = 0; i < Moduly.Count; i++)
                Moduly[ i ].FSort = (i + 1).ToString( "000" );
        }

        #endregion

        #region <<< Potvrzeni modulu (VFP VME19_VALID_MODUL) >>>

        /// <summary>
        /// VFP VME19_VALID_MODUL: kontrola a zapis modulu z dialogu / editace mrizky, pak zatrideni, delkove tolerance a vypocty
        /// <br>opravaDelkPridavku = zmena delkoveho pridavku v mrizce (VFP lOprDPrid - nepocitaji se delkove tolerance)</br>
        /// <br>zMrizky = editace bunky mrizky (VFP legrid)</br>
        /// </summary>
        public bool PotvrdModul(NavrhModulu n, bool opravaDelkPridavku = false, bool zMrizky = false)
        {
            Modul m = n.Modul;
            if (m.FDD01.Length == 0)
            {
                Zprava( "Není zadán modul." );
                return false;
            }
            if (m.FTollX.Length == 0)
            {
                Zprava( "Není zadán délkový přídavek." );
                return false;
            }
            // VFP: osa V a jediny modul -> pridavek '+' (RECCOUNT('tmv') = 1 vcetne prave vkladaneho)
            int pocetPo = n.Puvodni == null ? Moduly.Count + 1 : Moduly.Count;
            if (Tmx.FOsa == "V" && pocetPo == 1)
                m.FTollX = "1";
            if (m.FAc < 10 || m.FLc < 10 || (JeV( m.FDD01, "BCPQR", false ) && m.FBc < 10) || (JeV( m.FDD01, "GHILMODP", false ) && m.FDc < 10))
            {
                Zprava( "Minimální hodnota rozměrů musí být větší než 10." );
                return false;
            }
            if (!JeV( m.FDD01, "GHILMPDO", false ) && m.FDc > 0)
            {
                m.FDc = 0;
                m.FDk = 0;
                m.FDtm = 0;
            }
            if (!JeV( m.FDD01, "BCPQR", false ) && m.FBc > 0)
            {
                m.FBc = 0;
                m.FBk = 0;
                m.FBtm = 0;
            }

            TvarModulu t = TvarDDD( m.FDD01 );
            string ctyp = t?.Fdd03 ?? "";
            string cmodul = t?.Fdd02 ?? "";
            int mez = cmodul.IndexOf( ' ' );
            cmodul = mez < 0 ? "" : cmodul.Substring( 0, mez + 1 ).Trim();     // VFP LEFT(cmodul, AT(' ', cmodul))
            string cname = "";
            switch (m.FDD01)
            {
                case "A": cname = "D" + m.FAc; break;
                case "D": cname = "D" + m.FAc + " /d" + m.FDc; break;
                case "B": cname = "A" + m.FAc + " xB" + m.FBc; break;
                case "C":
                    cname = "D1" + m.FAc + " xD2" + m.FBc;
                    ctyp = m.FAc > m.FBc ? ">" : "<";
                    break;
            }

            // VFP nchange: 1 zmena cistych rozmeru / pridavku (kovane se prepocitaji), 2 zmena kovanych / tolerance, 9 beze zmeny
            int nchange = 0;
            Modul p = n.Puvodni;
            if (p != null)
            {
                int toll = TollZPridavku( m.FTollX );
                if (m.FAc != p.FAc || m.FBc != p.FBc || m.FLc != p.FLc || m.FDc != p.FDc)
                    nchange = 1;
                else if (m.FAk != p.FAk || m.FBk != p.FBk || m.FLk != p.FLk || m.FDk != p.FDk)
                    nchange = 2;
                else if (m.FAtp != p.FAtp || m.FAtm != p.FAtm || m.FBtp != p.FBtp || m.FBtm != p.FBtm
                         || m.FLtp != p.FLtp || m.FLtm != p.FLtm || m.FDtp != p.FDtp || m.FDtm != p.FDtm)
                    nchange = 2;
                else if (p.FTolL != toll && (m.FTollX == "1" || m.FTollX == "2" || m.FTollX == "3"))
                    nchange = 1;
                else
                    nchange = zMrizky ? 2 : 9;
            }

            m.FNakovek = false;
            m.FTextMod = cmodul;
            m.FNazev = cname;
            m.FTyp = ctyp;
            if (nchange < 2)
            {
                m.FAk = m.FBk = m.FLk = m.FDk = 0;
                m.FAtp = m.FAtm = m.FBtp = m.FBtm = m.FLtp = m.FLtm = m.FDtp = m.FDtm = 0;
            }
            m.FTolA = 1;
            m.FTolB = 1;
            m.FTolD = -1;
            m.FTolL = TollZPridavku( m.FTollX );

            UlozZalohu();      // VFP _tmv / _tmx (X_GET_WHEN) - chybny vypocet vrati stav pred upravou
            ZapisNavrh( n );
            Tmx.FModify = false;
            Zmeneno = true;

            // nchange pro vypocty: pokud uz vypocet probehl, zapne jej i u noveho / nezmeneneho modulu
            if (Tmx.FIsVypocet == "1" && (nchange == 0 || nchange == 9))
                nchange = 3;
            PoZmeneModulu( nchange, opravaDelkPridavku );
            return true;
        }

        /// <summary> VFP ftoll = ICASE(ftollx='1',1, ftollx='2',-1, 0) </summary>
        static int TollZPridavku(string tollx) => tollx == "1" ? 1 : tollx == "2" ? -1 : 0;

        #endregion

        #region <<< Potvrzeni nakovku (VFP VME19_VALID_NAKOVEK) >>>

        /// <summary> VFP VME19_VALID_NAKOVEK: kontrola a zapis nakovku z dialogu / editace mrizky, pak vypocty </summary>
        public bool PotvrdNakovek(NavrhModulu n)
        {
            Modul m = n.Modul;
            string typ = m.F2702 ?? "";
            if (JeV( typ, "MNK", false ) && Tmx.FDF01 != "90" && m.F2706 <= 0)
            {
                Zprava( "Rozměr D-A nesmí být 0." );
                return false;
            }
            if (JeV( typ, "Mz", false ) && m.F2707 <= 0)
            {
                Zprava( "Rozměr H-B nesmí být 0." );
                return false;
            }
            if (JeV( typ, "Zz", false ))
            {
                if (m.F2705 < 50)
                {
                    Zprava( "Minimální hodnota délky nákovku musí být 50." );
                    return false;
                }
            }
            else if (!JeV( typ, "O", true ) && m.F2705 < 10)
            {
                Zprava( "Minimální hodnota délky nákovku musí být 10." );
                return false;
            }
            if (JeV( m.F2704, "KIX", true ))
            {
                if (m.F2703 <= 0)
                {
                    Zprava( "Počet musí být větší než 0." );
                    return false;
                }
            }
            else if (m.F2703 < 5 || m.F2703 > 100)
            {
                Zprava( "Počet musí být mezi 5 a 100 %." );
                return false;
            }

            Polozka nak = NakovkyTypy().FirstOrDefault( x => x.Kod == typ ) ?? new Polozka();
            Polozka jedn = NakovkyJednotky().FirstOrDefault( x => x.Kod == (m.F2704 ?? "") ) ?? new Polozka();
            m.FNak1 = nak.Text;
            m.FNak1DA2 = CiselnikA201( "VYK_NAKOVKY", typ );
            m.FNak2 = m.F2703;
            m.FNakHm = m.F2710;
            m.FNak3 = jedn.Text;
            m.FNak3DA2 = CiselnikA201( "VYK_NAKOVKY_J", m.F2704 );

            string ctvar = TvarDDD( m.FDD01 )?.Fdd07 ?? "";
            if (m.FDD01 == "B")
                ctvar = typ == "z" ? "F" : "Y";
            else
                ctvar = typ == "z" ? "E" : JeV( m.FDD01, "AC", false ) ? "N" : ctvar;
            m.FNazev = nak.Doplnek.Trim() + " " + m.F2703 + jedn.Doplnek.Trim();
            m.FTyp = ctvar;
            m.FAc = m.F2706;
            m.FBc = m.F2707;
            m.FLc = m.F2705;
            m.FTypNak = typ;
            m.FAk = m.FAc;
            m.FBk = m.FBc;
            m.FLk = m.FLc;

            UlozZalohu();      // VFP _tmv / _tmx (X_GET_WHEN) - chybny vypocet vrati stav pred upravou
            ZapisNavrh( n );
            Tmx.FModify = false;
            Zmeneno = true;

            PoZmeneNakovku();

            // sestava nakovku (VFP tmx.flistnak): rucni nakovek pro zkousky -> tvar, jinak typ
            Tmx.FListNak = string.Concat( Moduly.Where( x => x.FNakovek ).Select( x => x.FNRucne == "R" && x.F2702 == "N" ? x.FTyp : x.F2702 ) );
            NaplnModuly();
            return true;
        }

        #endregion

        #region <<< Vymazani modulu (VFP VME19_MODUL_DEL, VME19_MODUL_ZAP) >>>

        /// <summary>
        /// VFP VME19_MODUL_DEL: vymaze modul (s nim i sousedni nakovky jineho tvaru) nebo jen nakovek; posledni modul = vymazat vse
        /// </summary>
        public bool SmazModul(Modul m)
        {
            if (m == null)
            {
                Zprava( "Napozicujte se sloupec (modul), který chcete vymazat." );
                return false;
            }
            if (Moduly.Count < 2)
            {
                SmazVse();
                return true;
            }
            if (!m.FNakovek && PocetModulu == 1 && PocetNakovku > 0)
            {
                Zprava( "Nelze - poslední modul.\nNejprve zrušte nákovky." );
                return false;
            }
            int i = Moduly.IndexOf( m );
            var smazat = new List<Modul> { m };
            bool nakovek = m.FNakovek;
            if (!nakovek)
            {
                // nakovky pred modulem (az 2) s jinym tvarem, jinak za modulem (VFP SKIP -1 / SKIP 1 s BOF / EOF)
                bool Nak(int j) => j >= 0 && j < Moduly.Count && Moduly[ j ].FNakovek && Moduly[ j ].FDD01 != m.FDD01;
                if (Nak( i - 1 ))
                {
                    smazat.Add( Moduly[ i - 1 ] );
                    if (Nak( i - 2 ))
                        smazat.Add( Moduly[ i - 2 ] );
                }
                else if (Nak( i + 1 ))
                {
                    smazat.Add( Moduly[ i + 1 ] );
                    if (Nak( i + 2 ))
                        smazat.Add( Moduly[ i + 2 ] );
                }
            }
            Moduly.RemoveAll( x => smazat.Contains( x ) );
            Precislovat();
            Zmeneno = true;
            PoSmazaniModulu( nakovek );
            return true;
        }

        /// <summary> VFP VME19_MODUL_ZAP: vymaze vsechny moduly a vysledky vypoctu (typ, normu, hmotnosti, delky) </summary>
        public void SmazVse()
        {
            Moduly.Clear();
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
            x.F1826 = 0;
            x.F1926 = x.F1927 = x.F1928 = x.F1929 = 0;
            x.FTusla = 0;
            x.F40C = x.F40K = x.F40TP = x.F40TM = 0;
            Zmeneno = true;
            NaplnModuly();
            // krok 5 zabiracky: VFP VME19_ZAB_08 - vymaze zabiracky
        }

        #endregion

        #region <<< Zahlavi vykovku (VFP VME19_VALID_TYP / NORMA / PTZ / VICEKUS) >>>

        /// <summary>
        /// VFP VME19_VALID_TYP: zmena tvaroveho zatrideni - vymaze moduly (s dotazem) a nastavi udaje zatrideni DDF
        /// <br>false = uzivatel zmenu odmitl (combo vratit na puvodni hodnotu)</br>
        /// </summary>
        public bool ZmenZatrideni(string fdf01)
        {
            fdf01 = (fdf01 ?? "").Trim();
            if (fdf01 == Tmx.FDF01X)
                return true;
            if (Moduly.Count > 0 && !Otazka( "Pozor !!\n\nZměna tvarového zatřídění výkovku.\nDoposud vstoupené údaje budou vymazány.\n\nPokračovat ?" ))
                return false;
            SmazVse();
            DataTable t = Dotaz( "VYK_DDF", "SELECT * FROM ddf WHERE fdf01 = @fdf01", new Dictionary<string, object> { { "fdf01", fdf01 } } );
            DataRow r = t != null && t.Rows.Count > 0 ? t.Rows[ 0 ] : null;
            var stary = Tmx;
            // VFP: novy tmx (vse prazdne) + udaje DDF + priznaky postupu
            Tmx = new RidiciUdaje
            {
                FDF01 = r == null ? fdf01 : S( r, "fdf01" ),
                FDF01X = r == null ? fdf01 : S( r, "fdf01" ),
                FDF05 = r == null ? "" : S( r, "fdf05" ),
                FDF06 = r == null ? "" : S( r, "fdf06" ),
                FOsa = r == null ? "" : S( r, "fdf08" ),
                FTvar = r == null ? "" : S( r, "fdf09" ),
                FModuly = r == null ? "" : S( r, "fdf10" ),
                FModNak = r == null ? "" : S( r, "fdf11" ),
                FPocMod = r == null ? 0 : I( r, "fdf12" ),
                FPocNak = r == null ? 0 : I( r, "fdf13" ),
                FIsPtz = stary.FIsPtz,
                FIsNak = stary.FIsNak,
                FNakText = stary.FNakText,
                FPtzText = stary.FPtzText,
                F1830 = stary.F1830
            };
            Zmeneno = true;
            NaplnModuly();
            return true;
        }

        /// <summary> VFP VME19_VALID_NORMA: text normy do hlavicky a prepocet </summary>
        public bool ZmenNormu(string fdh02)
        {
            Tmx.FDH02 = (fdh02 ?? "").Trim();
            if (Tmx.FOsa == "V" && Tmx.FDF01 != "90" && !KontrolaDelkovychTolerance( vypocet: true ))
                return false;
            DataTable t = Dotaz( "VYK_DDH", "SELECT * FROM ddh WHERE fdh01 = CAST(@fdh01 AS char(5)) AND fdh02 = @fdh02",
                new Dictionary<string, object> { { "fdh01", Tmx.FDH01 }, { "fdh02", Tmx.FDH02 } } );
            if (t != null && t.Rows.Count > 0)
            {
                DataRow r = t.Rows[ 0 ];
                Tmx.FDH03 = S( r, "fdh03" );
                Tmx.FDH04 = S( r, "fdh04" );
                Tmx.FDH05 = S( r, "fdh05" );
                Tmx.FDH06 = S( r, "fdh06" );
            }
            Zmeneno = true;
            if (Moduly.Count > 0)
                PrepocetVykovku();
            return true;
        }

        /// <summary> VFP VME19_VALID_PTZ: PTZ Ano / Ne / Rucne </summary>
        public void ZmenPtz(string fisptz)
        {
            Tmx.FIsPtz = (fisptz ?? "").Trim();
            Zmeneno = true;
            if (Moduly.Count == 0)
                return;
            if (Tmx.FIsPtz == "N" || Tmx.FIsPtz.Length == 0)       // VFP: tmx.fisptz $ 'N' (prazdny retezec je v kazdem)
                Tmx.F1826 = 0;
            if (Tmx.FDH02.Length > 0 || Tmx.FVicekus == "A")
                PrepocetVykovku();
        }

        /// <summary> VFP VME19_VALID_VICEKUS: jako vicekus - vynuluje kovane rozmery, hmotnosti a delky a prepocita </summary>
        public void ZmenVicekus(string vicekus)
        {
            // VFP: combo je vazane na tmx.f1829, skript ale testuje tmx.fvicekus, ktere se nikde neplni - prepocet se tedy nespusti (zachovano jako VFP)
            Tmx.F1829 = (vicekus ?? "").Trim();
            Zmeneno = true;
            if (Moduly.Count == 0 || Tmx.FVicekus != "A")
                return;
            foreach (Modul m in Moduly)
            {
                m.FAk = m.FBk = m.FLk = m.FDk = 0;
                m.FAtp = m.FAtm = m.FBtp = m.FBtm = m.FLtp = m.FLtm = m.FDtp = m.FDtm = 0;
            }
            Tmx.F1926 = Tmx.F1927 = Tmx.F1928 = Tmx.F1929 = 0;
            Tmx.FTusla = 0;
            Tmx.F40C = Tmx.F40K = Tmx.F40TP = Tmx.F40TM = 0;
            PrepocetVykovku();
        }

        /// <summary>
        /// VFP VME19_VALID_SAVE: delkove tolerance modulu - aspon jeden '+' a vic '+' nez '-'
        /// </summary>
        public bool KontrolaDelkovychTolerance(bool vypocet)
        {
            int n1 = Moduly.Count( m => m.FTolL == 1 ), n2 = Moduly.Count( m => m.FTolL == -1 );
            if (n1 == 0 || n2 >= n1)
            {
                Zprava( "Výkovek má chybně zadány délkové tolerance modulů.\n\n" + (vypocet ? "Nelze provést výpočet." : "Nelze uložit.") );
                return false;
            }
            return true;
        }

        #endregion

        #region <<< Napojeni na vypocty (VykovekVypocty.cs) >>>

        /// <summary> po zmene modulu (VFP VME19_VALID_MODUL za UPDATE tmv) </summary>
        /// <summary> tvarova zatrideni s delkovymi tolerancemi modulu (podelne, pouzdra, napravy) </summary>
        bool SDelkovouTolerenci => Tmx.FDF01 == "01" || Tmx.FDF01 == "02" || Tmx.FDF01 == "13";

        /// <summary>
        /// po zmene modulu (VFP VME19_VALID_MODUL za UPDATE tmv): zatrideni, delkove tolerance, kovane rozmery, hmotnost
        /// <br>nchange: 1 ciste rozmery / pridavek, 2 kovane / tolerance, 3 vypocet uz probehl, 9 beze zmeny</br>
        /// <br>zaloha (VFP _tmv / _tmx) vznikla pred zapisem modulu - chybny vypocet obnovi stav pred upravou</br>
        /// </summary>
        void PoZmeneModulu(int nchange, bool opravaDelkPridavku)
        {
            try
            {
                Zatrideni();
                if (SDelkovouTolerenci && !opravaDelkPridavku)
                    DelkoveTolerance();
                if (Tmx.FIsVypocet == "1" && (nchange == 0 || nchange == 9))
                    nchange = 3;
                if (Tmx.FDE01.Trim().Length > 0 && Tmx.FDH02.Trim().Length > 0)
                {
                    bool lok = true;
                    if (nchange == 1 || nchange == 3)
                        lok = VypoctyKovane();
                    else
                        VypoctyNakovku();
                    if (lok && (nchange == 1 || nchange == 2 || nchange == 3))
                        Hmotnost();
                }
                else
                    VypoctyNakovku();
            }
            finally
            {
                ZrusZalohu();
            }
            NaplnModuly();
        }

        /// <summary> po zmene nakovku (VFP VME19_VALID_NAKOVEK): mimo rucni tvar 90 rozmery nakovku a hmotnost </summary>
        void PoZmeneNakovku()
        {
            try
            {
                if (Tmx.FDF01 != "90")
                {
                    VypoctyNakovku();
                    Hmotnost();
                }
            }
            finally
            {
                ZrusZalohu();
            }
        }

        /// <summary> po vymazani modulu (VFP VME19_MODUL_DEL) </summary>
        void PoSmazaniModulu(bool nakovek)
        {
            Zatrideni();
            if (SDelkovouTolerenci)
                DelkoveTolerance();
            if (Tmx.FIsVypocet == "1")
                Vypocty( "1", nakovek );
            else
                NaplnModuly();
        }

        /// <summary> prepocet celeho vykovku (VFP VME19_A_VYPOCTY '1') - tlacitko Vypocet, norma, PTZ, vicekus </summary>
        public void PrepocetVykovku()
        {
            Vypocty( "1" );
        }

        #endregion

        #region <<< Ciselniky >>>

        /// <summary> tvar modulu - radek DDD </summary>
        public class TvarModulu
        {
            public string Fdd01 { get; set; } = "";
            public string Fdd02 { get; set; } = "";
            public string Fdd03 { get; set; } = "";
            public string Fdd07 { get; set; } = "";
            public string Fdd08 { get; set; } = "";
            public string Fdd09 { get; set; } = "";
            public string Fdd10 { get; set; } = "";
            public string Fdd11 { get; set; } = "";
            public string Fdd12 { get; set; } = "";
            public int Fdd13 { get; set; }
            public int Fdd14 { get; set; }
            public override string ToString() => Fdd02;
        }

        static List<TvarModulu> tvary;
        /// <summary> ciselnik tvaru modulu DDD (nacte se jednou) </summary>
        public static List<TvarModulu> Tvary()
        {
            if (tvary != null)
                return tvary;
            var l = new List<TvarModulu>();
            DataTable t = Dotaz( "VYK_DDD", "SELECT * FROM ddd WHERE f0 = ' ' ORDER BY fdd01" );
            if (t != null)
                foreach (DataRow r in t.Rows)
                    l.Add( new TvarModulu
                    {
                        Fdd01 = S( r, "fdd01" ),
                        Fdd02 = S( r, "fdd02" ),
                        Fdd03 = S( r, "fdd03" ),
                        Fdd07 = S( r, "fdd07" ),
                        Fdd08 = S( r, "fdd08" ),
                        Fdd09 = S( r, "fdd09" ),
                        Fdd10 = S( r, "fdd10" ),
                        Fdd11 = S( r, "fdd11" ),
                        Fdd12 = S( r, "fdd12" ),
                        Fdd13 = I( r, "fdd13" ),
                        Fdd14 = I( r, "fdd14" )
                    } );
            return tvary = l;
        }

        /// <summary> tvar modulu podle FDD01 (rozlisuje velka / mala pismena) </summary>
        public static TvarModulu TvarDDD(string fdd01) => Tvary().FirstOrDefault( x => x.Fdd01 == (fdd01 ?? "") );

        /// <summary>
        /// VFP VME19_WHERE_MODUL: tvary nabizene v dialogu modulu podle zatrideni a dosavadni sestavy
        /// </summary>
        public List<TvarModulu> NabidkaTvaru(NavrhModulu n)
        {
            bool modify = n.Akce == AkceModulu.Opravit;
            int pocet = PocetModulu;
            string moduly = Tmx.FModuly ?? "", listMod = n.ListMod ?? "", fdd12 = n.Fdd12 ?? "";
            return Tvary().Where( d =>
                moduly.Contains( d.Fdd01 ) && d.Fdd01.Length > 0
                && (d.Fdd10.Length == 0 || Chrany( d.Fdd10, Tmx.FListMod ?? "" ))
                && (d.Fdd11.Length == 0 || modify || !Chrany( d.Fdd11, Tmx.FListMod ?? "" ))
                && (fdd12.Length == 0 || fdd12.Contains( d.Fdd01 ))
                && (d.Fdd13 == 0 || pocet - (modify ? 1 : 0) >= d.Fdd13)
                && (d.Fdd14 == 0 || listMod.Count( c => c.ToString() == d.Fdd01 ) < d.Fdd14) ).ToList();
        }

        /// <summary> VFP Chrany(s1, s2, 1): nektery znak s1 je v s2 </summary>
        static bool Chrany(string s1, string s2) => (s1 ?? "").Trim().Any( c => (s2 ?? "").Trim().IndexOf( c ) >= 0 );

        /// <summary> VFP '$' pro jeden znak; prazdnyJeVsude = VFP chovani pro prazdny retezec </summary>
        static bool JeV(string znak, string mnozina, bool prazdnyJeVsude)
            => string.IsNullOrEmpty( znak ) ? prazdnyJeVsude : mnozina.Contains( znak );

        static readonly Dictionary<string, List<Polozka>> ciselniky = new Dictionary<string, List<Polozka>>();
        static readonly Dictionary<string, string> a201 = new Dictionary<string, string>();

        /// <summary> polozky TA1 sekce (fitem, fprompt, fcode) v poradi fsort </summary>
        public static List<Polozka> Ciselnik(string sekce, string podminka = "")
        {
            string klic = sekce + "|" + podminka;
            if (ciselniky.TryGetValue( klic, out var l ))
                return l;
            l = new List<Polozka>();
            DataTable t = Dotaz( "VYK_TA1", "SELECT RTRIM(fitem) AS fitem, RTRIM(fprompt) AS fprompt, RTRIM(fcode) AS fcode, RTRIM(fa201) AS fa201, CAST(fdata AS varchar(200)) AS fdata"
                + " FROM ta1 WHERE fsection = CAST(@s AS char(20)) AND f0 = ' ' ORDER BY fsort", new Dictionary<string, object> { { "s", sekce } } );
            if (t != null)
                foreach (DataRow r in t.Rows)
                {
                    // VFP VME19_2_CBO001: typy nakovku jen pokud typ vykovku neni v ta1.fdata
                    if (podminka.Length > 0 && S( r, "fdata" ).Contains( podminka ))
                        continue;
                    l.Add( new Polozka { Kod = Convert.ToString( r[ "fitem" ] ), Text = S( r, "fprompt" ), Doplnek = Convert.ToString( r[ "fcode" ] ) } );
                    a201[ sekce + "|" + Convert.ToString( r[ "fitem" ] ) ] = S( r, "fa201" );
                }
            ciselniky[ klic ] = l;
            return l;
        }

        static string CiselnikA201(string sekce, string kod)
        {
            Ciselnik( sekce );
            return a201.TryGetValue( sekce + "|" + (kod ?? ""), out var s ) ? s : "";
        }

        /// <summary> typy nakovku nabizene pro typ vykovku (VFP VME19_2_CBO001 - Charindex(tmx.fde01, ta1.fdata) = 0) </summary>
        public List<Polozka> NakovkyTypy(bool filtr = false) => Ciselnik( "VYK_NAKOVKY", filtr ? Tmx.FDE01 : "" );
        public static List<Polozka> NakovkyJednotky() => Ciselnik( "VYK_NAKOVKY_J" );
        public static List<Polozka> NakovkyVypocet() => Ciselnik( "VYK_NAKOVKY_V" );
        public static List<Polozka> Pridavky() => Ciselnik( "VYK_PRIDAVEK" );
        public static List<Polozka> PtzVolby() => Ciselnik( "VYK_PTZ" );
        public static List<Polozka> AnoNe() => Ciselnik( "VYK_ANO" );

        /// <summary> tvarova zatrideni DDF (combo tvar) </summary>
        public static List<Polozka> SeznamZatrideni()
        {
            const string klic = "DDF";
            if (ciselniky.TryGetValue( klic, out var l ))
                return l;
            l = new List<Polozka>();
            DataTable t = Dotaz( "VYK_DDFL", "SELECT fdf01, fdf05 FROM ddf WHERE f0 = ' ' ORDER BY fdf07" );
            if (t != null)
                foreach (DataRow r in t.Rows)
                    l.Add( new Polozka { Kod = S( r, "fdf01" ), Text = S( r, "fdf05" ) } );
            return ciselniky[ klic ] = l;
        }

        /// <summary> normy pro skupinu norem vykovku (VFP VME19_CBO030; hrubovaci nacrt = skupina HRUB1) </summary>
        public List<Polozka> Normy(bool hrubovaci = false)
        {
            var l = new List<Polozka>();
            DataTable t = hrubovaci
                ? Dotaz( "VYK_DDHL", "SELECT fdh02, fdh03 FROM ddh WHERE fdh01 = 'HRUB1' ORDER BY fdh07" )
                : Dotaz( "VYK_DDHL", "SELECT fdh02, fdh03 FROM ddh WHERE fdh01 = CAST(@fdh01 AS char(5)) AND f0 = ' ' ORDER BY fdh07",
                         new Dictionary<string, object> { { "fdh01", Tmx.FDH01 } } );
            if (t != null)
                foreach (DataRow r in t.Rows)
                    l.Add( new Polozka { Kod = S( r, "fdh02" ), Text = S( r, "fdh03" ) } );
            return l;
        }

        #endregion
    }
}
