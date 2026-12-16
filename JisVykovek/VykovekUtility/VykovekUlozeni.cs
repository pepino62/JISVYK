// Ulozeni vykovku - prevod VFP VME19_SAVE (SQL verze skriptu, sloupce podle TR2 VME19_*), jen SQL (bez DBF zapisu _TR_SAVE),
// vse v jedne SQL transakci - pri chybe se nezapise nic (VFP zapisoval bez transakce).
//   kontroly       VME19_VALID_SAVE2 (jen oprava), VME19_VALID_SPEC, typ vykovku, VME19_VALID_SAVE (delkove tolerance),
//                  VME19_VALID_SAVE1 (PTZ a nakovky z postupu), VME19_ZAB_15 (zabiracky x moduly)
//   klice          VFP _XGENKEY z DBF citace DA0 (KliceDbf): FDA01 nove provedeni, FDK02 moduly (nove provedeni / nove moduly
//                  s docasnym klicem '#'), FDL01 nove nakovky, FDM01 zabiracky noveho provedeni - pred transakci
//   zapis          DDA (VME19_DAA_I1 / _U1), DDK (VME19_SAVE01), DDL (VME19_SAVE02), jednokus S14 + D2 + stav zakazky (VME19_SAVE03),
//                  zabiracky DDM / DDN (VME19_ZAB_11 '1') nebo jejich zneplatneni (VME19_DDM_U1, _DDN_U1, _DDA_U2), S18 (VME19_SAVE04)
//   menu           VME19_02 #010 ulozit pod stavajicim provedenim, #020 jako nove provedeni, #040 do zasobniku (LastKeys FDA01ZAS),
//                  #050 priradit provedeni k BC (VME19_A_PROV_BC)
using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.OleDb;
using System.Linq;

namespace JISVYK.VykovekUtility
{
    /// <summary> zabiracka - VFP cursor tmz1 (DDM) </summary>
    public class Zabiracka
    {
        /// <summary> klic zabiracky DDM.FDM01 (VFP fz0) </summary>
        public string Fz0 { get; set; } = "";
        /// <summary> poradi DDM.FDM02 (VFP fz1) </summary>
        public string Fz1 { get; set; } = "";
        public string FTyp { get; set; } = "";
        public int FA { get; set; }
        public int FB { get; set; }
        /// <summary> stav: 1 zadavana (neuzavrena), 2 uzavrena / ulozena (VFP tmz1.fstav) - ukladaji se jen uzavrene </summary>
        public string FStav { get; set; } = "2";
        public bool Uzavrena => FStav == "2";

        /// <summary> popis zabiracky jako VFP VME19_ZAB_07 ('01- D:250', '01- A:255 xB:130', '01- 8Hr:300') </summary>
        public string Popis
        {
            get
            {
                switch (FTyp)
                {
                    case "D": return $"{Fz1}- D:{FA}";
                    case "Q": return $"{Fz1}- A:{FA} xB:{FB}";
                    case "H": return $"{Fz1}- 8Hr:{FA}";
                    default: return $"{Fz1}-";
                }
            }
        }
    }

    /// <summary> modul zabiracky - VFP cursor tmz2 (DDN) </summary>
    public class ZabirackaModul
    {
        /// <summary> klic modulu DDN.FDK02 (VFP fkey) </summary>
        public string FKey { get; set; } = "";
        public string Fz0 { get; set; } = "";
        public string Fz1 { get; set; } = "";
        /// <summary> poradi DDN.FDN01 (VFP fz2) </summary>
        public string Fz2 { get; set; } = "";
        public string FVyb { get; set; } = "";
        public int FDelka { get; set; }
        public int FHmot { get; set; }
    }

    public partial class Vykovek
    {
        /// <summary> zabiracky nactene k provedeni / predloze (VFP tmz1) </summary>
        public List<Zabiracka> Zabiracky { get; } = new List<Zabiracka>();
        /// <summary> moduly zabiracek (VFP tmz2) </summary>
        public List<ZabirackaModul> ZabirackyModuly { get; } = new List<ZabirackaModul>();

        /// <summary>
        /// VFP VME19_ZAB_12 - zabiracky provedeni (DDM) a jejich moduly (DDN); jen moduly vykovku mimo kovane vzorky (nakovek K)
        /// </summary>
        void NactiZabiracky(string fda01)
        {
            Zabiracky.Clear();
            ZabirackyModuly.Clear();
            var par = new Dictionary<string, object> { { "fda01", fda01 } };
            DataTable t = Dotaz( "VYK_DDM", "SELECT fdm01, fdm02, fdm03, fdm04, fdm05 FROM ddm WHERE ddm.fda01 = CAST(@fda01 AS char(5)) AND ddm.f0 = ' ' ORDER BY fdm02", par );
            if (t != null)
                foreach (DataRow r in t.Rows)
                    Zabiracky.Add( new Zabiracka { Fz0 = S( r, "fdm01" ), Fz1 = S( r, "fdm02" ), FTyp = S( r, "fdm03" ), FA = I( r, "fdm04" ), FB = I( r, "fdm05" ) } );
            t = Dotaz( "VYK_DDN", @"SELECT ddn.fdk02, ddn.fdm01, ddm.fdm02, ddn.fdn01, ddn.fdn02, ddn.fdn03, ddn.fdn04
                FROM ddn JOIN ddm ON ddn.fdm01 = ddm.fdm01 AND ddm.f0 = ' '
                WHERE ddn.fda01 = CAST(@fda01 AS char(5)) AND ddn.f0 = ' '
                ORDER BY ddm.fdm02, ddn.fdn01", par );
            if (t == null)
                return;
            var klice = new HashSet<string>( Moduly.Where( m => m.FTypNak != "K" ).Select( m => m.FKey ) );
            foreach (DataRow r in t.Rows)
            {
                string fkey = S( r, "fdk02" );
                if (!klice.Contains( fkey ))
                    continue;       // VFP: JOIN #moduly ... ftypnak != 'K'
                ZabirackyModuly.Add( new ZabirackaModul
                {
                    FKey = fkey,
                    Fz0 = S( r, "fdm01" ),
                    Fz1 = S( r, "fdm02" ),
                    Fz2 = S( r, "fdn01" ),
                    FVyb = S( r, "fdn02" ),
                    FDelka = I( r, "fdn03" ),
                    FHmot = I( r, "fdn04" )
                } );
            }
        }

        #region <<< menu ulozeni (VFP VME19_02) >>>

        /// <summary> VFP VME19_02 #010 "Uložit pod stávajícím provedením" - jen ulozene provedeni </summary>
        public bool LzeUlozitOpravu => JeUlozeneProvedeni;

        /// <summary> VFP VME19_02 #040 "Toto provedení do zásobníku" - role 001 </summary>
        public bool LzeDoZasobniku => Goa.JeRole( "001" ) && Hlavicka.F213.Length > 0 && Hlavicka.FDA01.Length > 0;

        /// <summary> VFP VME19_02 #050 "Přiřadit toto provedení k b.č." - role 001, provedeni neni prirazene k volajicimu BC </summary>
        public bool LzePriraditKBc => Goa.JeRole( "001" ) && JeUlozeneProvedeni && Hlavicka.F201.Length > 0 && Hlavicka.F213 != Hlavicka.F213X;

        bool JeUlozeneProvedeni => Hlavicka.F213.Length > 0 && Hlavicka.F213 != "??";

        #endregion

        #region <<< ulozeni (VFP VME19_SAVE) >>>

        /// <summary> jen testovaci harness: volano pred potvrzenim transakce ulozeni (klic provedeni); false = transakce se vrati </summary>
        public static Func<string, bool> TestPredPotvrzenim { get; set; }

        /// <summary>
        /// ulozi vykovek (VFP VME19_SAVE): noveProvedeni = false - pod stavajicim provedenim (VFP #010 = VALID_SAVE2 + SAVE '1'),
        /// true - jako nove provedeni (VFP #020 = SAVE '2'). Vraci true = ulozeno (Hlavicka.FDA01 / F213 = ulozene provedeni).
        /// Hlaseni a dotazy pres Zprava / Otazka; chyby SQL / klicu hlasi samo (nic se nezapise).
        /// </summary>
        public bool Uloz(bool noveProvedeni)
        {
            if (!noveProvedeni && !KontrolaPouzitiNaBc())
                return false;
            if (Hlavicka.F224.Length == 0)
                return false;
            if (!KontrolaSpec())
                return false;
            if (Tmx.FDE01.Trim().Length == 0)
            {
                Zprava( "Není zadán typ výkovku" );
                return false;
            }
            if (Tmx.FDF01 != "90" && !KontrolaDelkovychTolerance( vypocet: false ))
                return false;
            if (!KontrolaPtzANakovku())
                return false;
            // zabiracky: 2 = ulozit bez zabiracek (zneplatnit ulozene), 3 = ulozit i zabiracky
            int nSave = Tmx.FDF01 == "90" ? 2 : KontrolaZabiracek();
            if (nSave == 0 || nSave == 1)
                return false;

            try
            {
                UlozDoDatabaze( noveProvedeni, nSave );
            }
            catch (JisException ex)
            {
                if (!string.IsNullOrEmpty( ex.Text ))
                    Msg.Err( ex.Text, id: "Uložení výkovku" );
                return false;
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Uložení výkovku - výkovek nebyl uložen" );
                return false;
            }
            Zmeneno = false;
            return true;
        }

        /// <summary> VFP VME19_VALID_SAVE2 - provedeni pouzite na vice BC </summary>
        bool KontrolaPouzitiNaBc()
        {
            bool ok = false;
            if (JeUlozeneProvedeni)
            {
                int n = Convert.ToInt32( SpravaDat.Scalar( "SELECT COUNT(*) FROM d2 WHERE d2.f224 = CAST(@f224 AS char(4)) AND d2.f213 = CAST(@f213 AS char(2))",
                                                           new { f224 = Hlavicka.F224, f213 = Hlavicka.F213 } ) ?? 0 );
                ok = n < 2;
            }
            if (!ok)
                ok = Otazka( "Toto provedení již bylo použito na více bč.\nPřípadné změny se tak promítnou na všechna tato bč.\n\nPokračovat v uložení ?" );
            return ok;
        }

        /// <summary> VFP VME19_VALID_SPEC - rucni vykovek bez hmotnosti, matrice; rucni vykovek dostane typ 21 </summary>
        bool KontrolaSpec()
        {
            var x = Tmx;
            string dotaz = "";
            if (x.FDF01 == "90" && (x.F1927 == 0 || x.F1928 == 0))
                dotaz = "Pozor - výkovek nemá zadány hmotnosti (kovaná,spotřební).\nPokračovat v uložení ?";
            else if (x.FDF01 == "05" && (x.FDE01 == "60" || x.FDE01 == "61") && (x.FDA52.Trim().Length == 0 || x.FDA53.Trim().Length == 0))
                dotaz = "Pozor - výkovek nemá zadaná číslo matrice\nPokračovat v uložení ?";
            else if (x.FDF01 == "05" && x.FDA52.Trim().Length == 0)
                dotaz = "Pozor - výkovek nemá zadáno číslo matrice\nPokračovat v uložení ?";
            else if (x.FDF01 == "90")
                x.FDE01 = "21";     // VFP: rucne -> typ 21 (jen kdyz se predtim neptal - pri dotazu Exit pred UPDATE)
            return dotaz.Length == 0 || Otazka( dotaz );
        }

        /// <summary> VFP VME19_VALID_SAVE1 - PTZ a nakovky pozadovane postupem </summary>
        bool KontrolaPtzANakovku()
        {
            var x = Tmx;
            int nak = Moduly.Count( m => m.FNakovek );
            if (x.FNakText == "Ano" && nak == 0 && !Otazka( "V postupu jsou požadovány nákovky,\nale výkovek žádné neobsahuje.\n\nPřesto uložit ?" ))
                return false;
            if (x.FNakText == "Ne" && nak > 0 && !Otazka( "V postupu nejsou požadovány nákovky,\nale výkovek je obsahuje.\n\nPřesto uložit ?" ))
                return false;
            if (x.FPtzText == "Ano" && x.F1826 == 0 && !Otazka( "V postupu je požadováno PTZ,\nale výkovek žádné neobsahuje.\n\nPřesto uložit ?" ))
                return false;
            if (x.FPtzText == "Ne" && x.F1826 > 0 && !Otazka( "V postupu není požadováno PTZ,\nale výkovek je obsahuje.\n\nPřesto uložit ?" ))
                return false;
            return true;
        }

        /// <summary>
        /// VFP VME19_ZAB_15 '1' - srovnani zabiracek s moduly: 3 = ulozit i zabiracky, 2 = ulozit bez zabiracek, 0 / 1 = neukladat
        /// <br>VFP xNabidka(' Neukládat výkovek ; Uložit,ale bez zabiraček ') - zde dotaz Ano = bez zabiracek</br>
        /// </summary>
        int KontrolaZabiracek() => KontrolaZabiracek( zUlozeniVykovku: true );

        /// <summary>
        /// VFP VME19_ZAB_15: zUlozeniVykovku = '1' (dotaz ulozit bez zabiracek), jinak '2' (ulozeni jen zabiracek - nesoulad = nelze ulozit)
        /// <br>C#: srovnavaji se jen uzavrene zabiracky (ukladaji se jen ty; VFP bral i moduly prave zadavane zabiracky)</br>
        /// </summary>
        int KontrolaZabiracek(bool zUlozeniVykovku)
        {
            var uz = ModulyUzavrenychZabiracek().ToList();
            if (uz.Count > 0)
            {
                var vse = new HashSet<string>( Moduly.Select( m => m.FKey ) );
                bool nesouhlasi = uz.Any( z => !vse.Contains( z.FKey ) );
                if (!nesouhlasi)
                {
                    var vZab = new HashSet<string>( uz.Select( z => z.FKey ) );
                    nesouhlasi = Moduly.Any( m => m.FTypNak != "K" && !vZab.Contains( m.FKey ) );     // kovane vzorky se nesrovnavaji
                }
                if (nesouhlasi)
                {
                    if (!zUlozeniVykovku)
                    {
                        Zprava( "Počet modulů ve výkovku neodpovídá počtu modulů v zabíračce.\n\nNelze uložit !" );
                        return 0;
                    }
                    return Otazka( "Počet modulů ve výkovku neodpovídá počtu modulů v zabíračce.\n\nUložit výkovek bez zabíraček ?\n(Ne = výkovek neukládat)" ) ? 2 : 1;
                }
                return 3;
            }
            if ((Tmx.FDF01 == "01" || Tmx.FDF01 == "02") && !(Tmx.FDE01 == " 1" || Tmx.FDE01 == " 2" || Tmx.FDE01 == " 9"))
                if (!Otazka( "Výkovek nemá zabíračky\n\nPokračovat v uložení ?" ))
                    return 0;
            return 3;
        }

        /// <summary> moduly uzavrenych zabiracek (ukladaji se) </summary>
        IEnumerable<ZabirackaModul> ModulyUzavrenychZabiracek()
        {
            var uz = new HashSet<string>( Zabiracky.Where( z => z.Uzavrena ).Select( z => z.Fz0 ) );
            return ZabirackyModuly.Where( z => uz.Contains( z.Fz0 ) );
        }

        /// <summary> prikaz SQL; chyba (-1, hlaseni uz zobrazila SpravaDat) = vyjimka a navrat transakce </summary>
        static int Prikaz(string sql, object par)
        {
            int n = SpravaDat.ExecPocet( sql, par );
            if (n < 0)
                throw new JisException( "" );
            return n;
        }

        static DataTable Tabulka(string sql, object par)
        {
            var dt = new DataTable();
            if (!SpravaDat.DataFromSelect( "VYK_ULOZ", sql, _addProCmd: false, hide: 1, _parametry: par as Dictionary<string, object> ))
                throw new JisException( "" );
            return Goa.Table( "VYK_ULOZ" )?.Copy() ?? dt;
        }

        void UlozDoDatabaze(bool noveProvedeni, int nSave)
        {
            var h = Hlavicka;
            var x = Tmx;
            string ukey = (Goa.Ukey ?? "").Trim();
            string skey = (Goa.Skey ?? "").Trim();
            DateTime ted = DateTime.Now;

            // --- priprava pred transakci (cteni + klice z DBF) ---
            bool lnew = !(h.FDA01.Length > 0 && !noveProvedeni);
            string fda01 = h.FDA01, f213 = h.F213;
            var poradi = Moduly.OrderBy( m => m.FSort, StringComparer.Ordinal ).ToList();
            var noveKlice = new Dictionary<string, string>();      // stary klic modulu -> novy (zabiracky)
            var noveZab = new Dictionary<string, string>();        // stary klic zabiracky -> novy
            if (lnew)
            {
                string posledni = Convert.ToString( SpravaDat.Scalar( "SELECT TOP 1 f213 FROM dda WHERE f224 = CAST(@f224 AS char(4)) ORDER BY f213 DESC", new { f224 = h.F224 } ) ?? "" ).Trim();
                f213 = posledni.Length == 0 ? "01" : (Val( posledni ) + 1).ToString( "00" );
                fda01 = KliceDbf.GenKey( "FDA01" );
                if (noveProvedeni)
                {
                    // jako nove provedeni - nove klice modulu a zabiracek
                    foreach (Modul m in poradi)
                        noveKlice[ m.FKey ] = KliceDbf.GenKey( "FDK02" );
                    foreach (Zabiracka z in Zabiracky.Where( z => z.Uzavrena ).OrderBy( z => z.Fz1, StringComparer.Ordinal ))
                        noveZab[ z.Fz0 ] = KliceDbf.GenKey( "FDM01" );
                }
            }
            // C#: moduly pridane v editaci maji docasny klic (VFP generoval klic uz pri pridani)
            foreach (Modul m in poradi.Where( m => JeNovyKlic( m.FKey ) && !noveKlice.ContainsKey( m.FKey ) ))
                noveKlice[ m.FKey ] = KliceDbf.GenKey( "FDK02" );
            // C#: nove zabiracky maji docasny klic (VFP generoval FDM01 uz pri zalozeni zabiracky)
            if (nSave == 3)
                KliceNovychZabiracek( noveZab );

            var parA = new Dictionary<string, object> { { "fda01", fda01 } };
            // ulozeny stav DDK / DDL (VFP _ddk ORDER BY fdk01, _ddl bez razeni)
            var ddk = lnew ? new List<string>() : Tabulka( "SELECT fdk01 FROM ddk WHERE ddk.fda01 = CAST(@fda01 AS char(5)) ORDER BY fdk01", parA )
                                                   .Rows.Cast<DataRow>().Select( r => S( r, "fdk01" ) ).ToList();
            var ddl = lnew ? new List<string>() : Tabulka( "SELECT fdl01 FROM ddl WHERE ddl.fda01 = CAST(@fda01 AS char(5)) ORDER BY fdl01", parA )
                                                   .Rows.Cast<DataRow>().Select( r => S( r, "fdl01" ) ).ToList();
            var nakovky = poradi.Where( m => m.FNakovek ).ToList();
            var klicNak = new List<string>();
            for (int i = 0; i < nakovky.Count; i++)
                klicNak.Add( i < ddl.Count ? ddl[ i ] : KliceDbf.GenKey( "FDL01" ) );
            string f1827 = Convert.ToString( SpravaDat.Scalar( "SELECT dde.f1827 FROM dde WHERE dde.fde01 = CAST(@fde01 AS char(2))", new { fde01 = x.FDE01 } ) ?? "" ).TrimEnd();
            bool s18 = Convert.ToInt32( SpravaDat.Scalar( "SELECT COUNT(*) FROM s18 WHERE s18.f224 = CAST(@f224 AS char(4)) AND s18.f213 = CAST(@f213 AS char(2))",
                                                          new { f224 = h.F224, f213 } ) ?? 0 ) > 0;

            string Klic(Modul m) => noveKlice.TryGetValue( m.FKey, out string k ) ? k : m.FKey;
            var bezNak = poradi.Where( m => !m.FNakovek ).ToList();
            bool jednokus = x.F1829 == "A";
            // VFP _tmv: jednokus jen ciste rozmery, jinak kovane
            int fa = bezNak.Count == 0 ? 0 : jednokus ? bezNak.Max( m => m.FAc ) : bezNak.Max( m => m.FAk );
            int fb = bezNak.Count == 0 ? 0 : jednokus ? bezNak.Max( m => m.FBc ) : bezNak.Max( m => m.FBk );
            int fl = bezNak.Count == 0 ? 0 : jednokus ? bezNak.Max( m => m.FLc ) : bezNak.Max( m => m.FLk );
            int fd = bezNak.Count == 0 ? 0 : jednokus ? bezNak.Max( m => m.FDc ) : bezNak.Max( m => m.FDk );

            using (var tr = SpravaDat.Transakce())
            {
                // --- DDA (VME19_DAA_I1 + VME19_DAA_U1) ---
                if (lnew)
                    Prikaz( "INSERT INTO dda (f224, f213, fda01) VALUES (@f224, @f213, @fda01)", new { f224 = h.F224, f213, fda01 } );
                Prikaz( @"UPDATE dda SET f224 = @f224, f213 = @f213, fda01 = @fda01, fde01 = @fde01, fdf01 = @fdf01, fda02 = @fda02, fda03 = @fda03,
                            fda04 = @fda04, fda05 = @fda05, fda06 = @fda06, fda07 = @fda07, fda10 = @fda10, fda11 = @fda11, fda12 = @fda12, fda13 = @fda13,
                            fdh01 = @fdh01, fdh02 = @fdh02, fda20 = @fda20, fda21 = @fda21, fda22 = @fda22, fda23 = @fda23,
                            fda24 = @fda24, fda25 = @fda25, fda26 = @fda26, fda27 = @fda27, fda30 = @fda30, fda31 = @fda31,
                            fda40 = @fda40, fda41 = @fda41, fda42 = @fda42, fda43 = @fda43, fda44 = @fda44, fda45 = @fda45, fda46 = @fda46,
                            fda50 = @fda50, fda51 = @fda51, fda52 = @fda52, fda53 = @fda53, fda54 = @fda54, fda55 = @fda55, fda56 = @fda56
                          WHERE dda.fda01 = CAST(@fda01 AS char(5))",
                    new Dictionary<string, object>
                    {
                        { "f224", h.F224 }, { "f213", f213 }, { "fda01", fda01 }, { "fde01", x.FDE01 }, { "fdf01", x.FDF01 }, { "fda02", x.F1830 },
                        { "fda03", x.F1829.Length == 0 ? "N" : x.F1829 }, { "fda04", x.F1826 }, { "fda05", x.FIsPtz.Length == 0 ? "N" : x.FIsPtz },
                        { "fda06", nakovky.Count }, { "fda07", bezNak.Count },
                        { "fda10", x.F1926 }, { "fda11", x.F1927 }, { "fda12", x.F1928 }, { "fda13", x.F1929 }, { "fdh01", x.FDH01 }, { "fdh02", x.FDH02 },
                        { "fda20", fa }, { "fda21", fb }, { "fda22", fl }, { "fda23", fd },
                        { "fda24", x.F40C }, { "fda25", x.F40K }, { "fda26", x.F40TP }, { "fda27", x.F40TM }, { "fda30", ukey }, { "fda31", ted },
                        { "fda40", x.FXPrid }, { "fda41", (decimal)Vfp.Round( x.FXTolP, 1 ) }, { "fda42", (decimal)Vfp.Round( x.FXTolM, 1 ) },
                        { "fda43", x.FXPrid_D }, { "fda44", (decimal)Vfp.Round( x.FXTolP_D, 1 ) }, { "fda45", (decimal)Vfp.Round( x.FXTolM_D, 1 ) }, { "fda46", x.FXRucne },
                        { "fda50", x.FDH02.Trim().Length > 0 || x.FDF01 == "90" ? "R" : "P" }, { "fda51", x.FDA51 }, { "fda52", x.FDA52 }, { "fda53", x.FDA53 },
                        { "fda54", x.FDA54 }, { "fda55", x.FDA55 }, { "fda56", x.FDA56 }
                    } );

                // --- DDK moduly (VME19_SAVE01): zneplatni ulozene, radky se pouziji znovu v poradi fdk01, dalsi se pridaji ---
                Prikaz( "UPDATE ddk SET f0 = '1' WHERE ddk.fda01 = CAST(@fda01 AS char(5))", parA );
                string cfdk01 = ddk.Count == 0 ? "00" : ddk[ 0 ];
                int iDdk = 0;
                foreach (Modul m in poradi)
                {
                    if (iDdk >= ddk.Count)
                    {
                        cfdk01 = (Val( cfdk01 ) + 1).ToString( "00" );
                        Prikaz( "INSERT INTO ddk (fda01, fdk01) VALUES (@fda01, @fdk01)", new { fda01, fdk01 = cfdk01 } );
                    }
                    else
                        cfdk01 = ddk[ iDdk++ ];
                    Prikaz( @"UPDATE ddk SET f0 = '', fdk01 = @fdk01, fdk02 = @fdk02, fdk03 = @fdk03, fdd01 = @fdd01, fdk04 = @fdk04,
                                fdk10 = @fdk10, fdk11 = @fdk11, fdk12 = @fdk12, fdk13 = @fdk13, fdk14 = @fdk14,
                                fdk20 = @fdk20, fdk21 = @fdk21, fdk22 = @fdk22, fdk23 = @fdk23, fdk24 = @fdk24,
                                fdk30 = @fdk30, fdk31 = @fdk31, fdk32 = @fdk32, fdk33 = @fdk33, fdk34 = @fdk34,
                                fdk40 = @fdk40, fdk41 = @fdk41, fdk42 = @fdk42, fdk43 = @fdk43, fdk44 = @fdk44, fdk60 = @fdk60, fdk61 = @fdk61
                              WHERE ddk.fda01 = CAST(@fda01 AS char(5)) AND ddk.fdk01 = CAST(@fdk01 AS char(2))",
                        new Dictionary<string, object>
                        {
                            { "fda01", fda01 }, { "fdk01", cfdk01 }, { "fdk02", Klic( m ) }, { "fdk03", m.FTyp ?? "" }, { "fdd01", m.FDD01 ?? "" },
                            { "fdk04", m.FNakovek ? "N" : "" },
                            { "fdk10", m.FTolA }, { "fdk11", m.FAc }, { "fdk12", m.FAk }, { "fdk13", Dec1( m.FAtp ) }, { "fdk14", Dec1( m.FAtm ) },
                            { "fdk20", m.FTolB }, { "fdk21", m.FBc }, { "fdk22", m.FBk }, { "fdk23", Dec1( m.FBtp ) }, { "fdk24", Dec1( m.FBtm ) },
                            { "fdk30", m.FTolL }, { "fdk31", m.FLc }, { "fdk32", m.FLk }, { "fdk33", Dec1( m.FLtp ) }, { "fdk34", Dec1( m.FLtm ) },
                            { "fdk40", m.FTolD }, { "fdk41", m.FDc }, { "fdk42", m.FDk }, { "fdk43", Dec1( m.FDtp ) }, { "fdk44", Dec1( m.FDtm ) },
                            { "fdk60", Vfp.N( m.FHmot ) }, { "fdk61", (decimal)Vfp.Round( m.FDgPz, 2 ) }
                        } );
                }

                // --- DDL nakovky (VME19_SAVE02) ---
                Prikaz( "UPDATE ddl SET f0 = '1' WHERE ddl.fda01 = CAST(@fda01 AS char(5))", parA );
                for (int i = 0; i < nakovky.Count; i++)
                {
                    Modul m = nakovky[ i ];
                    if (i >= ddl.Count)
                        Prikaz( "INSERT INTO ddl (fda01, fdl01) VALUES (@fda01, @fdl01)", new { fda01, fdl01 = klicNak[ i ] } );
                    Prikaz( @"UPDATE ddl SET f0 = '', f224 = @f224, f213 = @f213, fdk02 = @fdk02, fdl02 = @fdl02, fdl03 = @fdl03, fdl04 = @fdl04,
                                fdl05 = @fdl05, fdl06 = @fdl06, fdl07 = @fdl07, fdl08 = @fdl08, fdl09 = @fdl09, fdl10 = @fdl10
                              WHERE ddl.fdl01 = CAST(@fdl01 AS char(5))",
                        new Dictionary<string, object>
                        {
                            { "f224", h.F224 }, { "f213", f213 }, { "fdk02", Klic( m ) }, { "fdl02", m.F2702 ?? "" }, { "fdl03", m.F2703 }, { "fdl04", m.F2704 ?? "" },
                            { "fdl05", m.F2705 }, { "fdl06", m.F2706 }, { "fdl07", m.F2707 }, { "fdl08", m.F2701 }, { "fdl09", m.F2710 }, { "fdl10", m.FNRucne ?? "" },
                            { "fdl01", klicNak[ i ] }
                        } );
                }

                // --- jednokus (VME19_SAVE03): S14, D2, stav zakazky ---
                if (jednokus)
                {
                    Prikaz( @"INSERT INTO s14 (f201, f101, f1827, f206, f204, f1405, f1406, f1407, f1408, f1409, f1826)
                              VALUES (@f201, @f101, @f1827, @f206, @f204, @f1405, @f1406, @f1407, @f1408, @f1409, @f1826)",
                        new Dictionary<string, object>
                        {
                            { "f201", h.F201 }, { "f101", h.F101 }, { "f1827", x.FDE01 }, { "f206", h.F250 }, { "f204", h.F204 },
                            { "f1405", bezNak.Count == 0 ? 0 : bezNak.Max( m => m.FAc ) }, { "f1406", bezNak.Count == 0 ? 0 : bezNak.Max( m => m.FBc ) },
                            { "f1407", bezNak.Count == 0 ? 0 : bezNak.Max( m => m.FLc ) }, { "f1408", bezNak.Count == 0 ? 0 : bezNak.Max( m => m.FDc ) },
                            { "f1409", h.FNak }, { "f1826", x.F1826 }
                        } );
                    Prikaz( "UPDATE d2 SET f203 = 'A', f213 = @f213 WHERE d2.f201 = CAST(@f201 AS char(5))", new { f213, f201 = h.F201 } );     // VME19_D2_U1
                    StavZakazky( h.F101 );
                }

                // --- zabiracky ---
                if (nSave == 2)
                {
                    // neukladat zabiracky - zneplatni ulozeny stav (VME19_DDM_U1, _DDN_U1, _DDA_U2)
                    Prikaz( "UPDATE ddm SET f0 = '1' WHERE ddm.fda01 = CAST(@fda01 AS char(5))", parA );
                    Prikaz( "UPDATE ddn SET f0 = '1' WHERE ddn.fda01 = CAST(@fda01 AS char(5))", parA );
                    Prikaz( "UPDATE dda SET fda08 = 0 WHERE dda.fda01 = CAST(@fda01 AS char(5))", parA );
                }
                else
                    UlozZabiracky( fda01, ukey, noveKlice, noveZab );

                // --- S18 (VME19_SAVE04) ---
                if (!s18)
                    Prikaz( "INSERT INTO s18 (f224, f213) VALUES (@f224, @f213)", new { f224 = h.F224, f213 } );
                Prikaz( @"UPDATE s18 SET f1 = @f1, f2 = @f2, f1826 = @f1826, f1827 = @f1827, f1829 = @f1829, f1830 = @f1830,
                            f1926 = @f1926, f1927 = @f1927, f1928 = @f1928, f1929 = @f1929
                          WHERE s18.f224 = CAST(@f224 AS char(4)) AND s18.f213 = CAST(@f213 AS char(2))",
                    new Dictionary<string, object>
                    {
                        { "f1", ukey }, { "f2", ted.Date }, { "f1826", x.F1826 }, { "f1827", f1827 }, { "f1829", x.F1829.Length == 0 ? "N" : x.F1829 },
                        { "f1830", x.F1830 }, { "f1926", x.F1926 }, { "f1927", x.F1927 }, { "f1928", x.F1928 }, { "f1929", x.F1929 },
                        { "f224", h.F224 }, { "f213", f213 }
                    } );
                if (TestPredPotvrzenim != null && !TestPredPotvrzenim( fda01 ))
                    throw new JisException( "" );       // testovaci harness: transakce se vrati
                tr.Commit();
            }

            // --- po ulozeni: novy stav v pameti (VFP UPDATE tmp SET f213, fda01, fsave) ---
            foreach (Modul m in poradi)
                m.FKey = Klic( m );
            foreach (ZabirackaModul z in ZabirackyModuly)
            {
                if (noveKlice.TryGetValue( z.FKey, out string k ))
                    z.FKey = k;
                if (noveZab.TryGetValue( z.Fz0, out string kz ))
                    z.Fz0 = kz;
            }
            foreach (Zabiracka z in Zabiracky)
                if (noveZab.TryGetValue( z.Fz0, out string kz ))
                    z.Fz0 = kz;
            if (nSave == 2)
            {
                Zabiracky.Clear();
                ZabirackyModuly.Clear();
            }
            h.FDA01 = fda01;
            h.F213 = f213;
            if (jednokus && h.F201.Length > 0)
            {
                h.F213X = f213;
                h.FD2 = "P";
            }
            FDA01Nacteno = fda01;
            Tmx.FIsVypocet = "1";
        }

        /// <summary>
        /// VFP VME19_ZAB_11 '1' - zabiracky: ulozene zneplatni a vsechny zapise znovu (VFP "UPRAVENO vse oznaci 1 a pak ulozi nove"),
        /// pocet zabiracek do DDA.FDA08
        /// </summary>
        void UlozZabiracky(string fda01, string ukey, Dictionary<string, string> noveKlice, Dictionary<string, string> noveZab)
        {
            var parA = new Dictionary<string, object> { { "fda01", fda01 } };
            string Zab(string fz0) => noveZab.TryGetValue( fz0, out string k ) ? k : fz0;
            Prikaz( "UPDATE ddm SET f0 = '1' WHERE ddm.fda01 = CAST(@fda01 AS char(5))", parA );
            int ni = 0;
            foreach (Zabiracka z in Zabiracky.Where( z => z.Uzavrena ).OrderBy( z => z.Fz1, StringComparer.Ordinal ))
            {
                ni++;
                Prikaz( @"INSERT INTO ddm (fda01, fdm01, fdm02, fdm03, fdm04, fdm05, fdm10, fdm11) VALUES (@fda01, @fdm01, @fdm02, @fdm03, @fdm04, @fdm05, @fdm10, @fdm11)",
                    new { fda01, fdm01 = Zab( z.Fz0 ), fdm02 = z.Fz1, fdm03 = z.FTyp, fdm04 = z.FA, fdm05 = z.FB, fdm10 = ukey, fdm11 = DateTime.Today } );
            }
            Prikaz( "UPDATE dda SET fda08 = @ni WHERE dda.fda01 = CAST(@fda01 AS char(5))", new { ni, fda01 } );
            Prikaz( "UPDATE ddn SET f0 = '1' WHERE ddn.fda01 = CAST(@fda01 AS char(5))", parA );
            foreach (ZabirackaModul z in ModulyUzavrenychZabiracek().OrderBy( z => z.Fz1 + z.Fz2, StringComparer.Ordinal ))
                Prikaz( "INSERT INTO ddn (fda01, fdm01, fdn01, fdn02, fdn03, fdn04, fdk02) VALUES (@fda01, @fdm01, @fdn01, @fdn02, @fdn03, @fdn04, @fdk02)",
                    new
                    {
                        fda01, fdm01 = Zab( z.Fz0 ), fdn01 = z.Fz2, fdn02 = z.FVyb, fdn03 = z.FDelka, fdn04 = z.FHmot,
                        fdk02 = noveKlice.TryGetValue( z.FKey, out string k ) ? k : z.FKey
                    } );
        }

        /// <summary> VFP VME10_0STAV - stav zakazky d1.f01 = nejnizsi stav jejich BC, d1.f121 = pozadavek hrubovani (d2.f221) </summary>
        internal static void StavZakazky(string f101)
        {
            f101 = (f101 ?? "").Trim();
            if (f101.Length == 0)
                return;
            var par = new Dictionary<string, object> { { "f101", f101 } };
            string stavy = new string( Tabulka( "SELECT DISTINCT d2.f01 FROM d2 WHERE d2.f101 = CAST(@f101 AS char(5))", par )
                                           .Rows.Cast<DataRow>().SelectMany( r => Convert.ToString( r[ "f01" ] ) ).OrderBy( c => c ).ToArray() );     // VFP Chrsort
            string cf01 = stavy.Length > 0 ? stavy.Substring( 0, 1 ) : " ";
            DataTable hrub = Tabulka( "SELECT DISTINCT d2.f221 FROM d2 WHERE d2.f101 = CAST(@f101 AS char(5)) AND d2.f221 != ' ' ORDER BY d2.f221", par );
            string cf121 = hrub.Rows.Count > 0 ? (Convert.ToString( hrub.Rows[ 0 ][ "f221" ] ) + " ").Substring( 0, 1 ) : " ";
            Prikaz( "UPDATE d1 SET f01 = @f01, f121 = @f121 WHERE d1.f101 = CAST(@f101 AS char(5))", new { f01 = cf01, f121 = cf121, f101 } );     // VME10_D1_U_STAV
        }

        static decimal Dec1(double x) => (decimal)Vfp.Round( x, 1 );

        /// <summary> VFP VAL() pro kratky ciselny klic (neciselny = 0) </summary>
        static int Val(string s) => int.TryParse( (s ?? "").Trim(), out int n ) ? n : 0;

        #endregion

        #region <<< prirazeni k BC (VFP VME19_A_PROV_BC), zasobnik (VME19_02#040) >>>

        /// <summary>
        /// VFP VME19_A_PROV_BC - priradi ulozene provedeni k BC: jednokus D2.F203 = 'A' (+ F213, TR VME19_D2_U1), jinak D2.F213;
        /// sikana D92 20/27. Vraci true = prirazeno.
        /// </summary>
        public bool PriraditKBc()
        {
            var h = Hlavicka;
            if (h.F201.Length == 0 || h.F213.Length == 0)
                return false;
            if (!KontrolaPtzANakovku())
                return false;
            string ukey = (Goa.Ukey ?? "").Trim(), skey = (Goa.Skey ?? "").Trim();
            bool jednokus = Tmx.F1829 == "A";
            try
            {
                using (var tr = SpravaDat.Transakce())
                {
                    if (jednokus)
                        Prikaz( "UPDATE d2 SET f203 = 'A', f213 = @f213 WHERE d2.f201 = CAST(@f201 AS char(5))", new { f213 = h.F213, f201 = h.F201 } );
                    else
                        Prikaz( "UPDATE d2 SET f213 = @f213 WHERE d2.f201 = CAST(@f201 AS char(5))", new { f213 = h.F213, f201 = h.F201 } );
                    Prikaz( @"INSERT INTO d92 (f0, f9201, f9202, f9203, f9204, f9205, f9206, ukey, skey)
                              VALUES ('', '20', '27', @f201, @dnes, @cas, @f9206, @ukey, @skey)",
                        new { f201 = h.F201, dnes = DateTime.Today, cas = DateTime.Now.ToString( "HH:mm:ss" ), f9206 = jednokus ? "" : h.F213, ukey, skey } );
                    tr.Commit();
                }
            }
            catch (JisException ex)
            {
                if (!string.IsNullOrEmpty( ex.Text ))
                    Msg.Err( ex.Text, id: "Přiřazení provedení k b.č." );
                return false;
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Přiřazení provedení k b.č." );
                return false;
            }
            h.F213X = h.F213;
            h.FD2 = "P";
            return true;
        }

        /// <summary> soubor VFP LastKeys (goa.cPathTmp + LastKeys.dbf) - App.config CestaLastKeys, jinak c:\tmp\LastKeys.dbf </summary>
        static string SouborLastKeys
        {
            get
            {
                string s = (ConfigurationManager.AppSettings[ "CestaLastKeys" ] ?? "").Trim();
                return s.Length > 0 ? s : @"c:\tmp\LastKeys.dbf";
            }
        }

        /// <summary> VFP VME19_02#040 - xSetLastKey('FDA01ZAS', fda01): provedeni do zasobniku (predloha pro VFP VME18 / VME19_005CALL, 006CALL) </summary>
        public bool DoZasobniku() => DoZasobniku( Hlavicka.FDA01 );

        /// <summary> xSetLastKey('FDA01ZAS', fda01) - i VFP VME18_05DOZAS (archiv vykovku JIS018) </summary>
        public static bool DoZasobniku(string fda01)
        {
            fda01 = (fda01 ?? "").Trim();
            if (fda01.Length == 0)
                return false;
            try
            {
                string soubor = SouborLastKeys;
                using (var c = new OleDbConnection( $"Provider=VFPOLEDB.1;Data Source={System.IO.Path.GetDirectoryName( soubor )};Collating Sequence=MACHINE" ))
                {
                    c.Open();
                    string tab = System.IO.Path.GetFileNameWithoutExtension( soubor );
                    int n;
                    using (var cmd = new OleDbCommand( $"UPDATE {tab} SET fvalue = ? WHERE ALLTRIM(fkey) == 'FDA01ZAS'", c ))
                    {
                        cmd.Parameters.AddWithValue( "v", fda01 );
                        n = cmd.ExecuteNonQuery();
                    }
                    if (n == 0)
                        // F0 nepovoluje NULL (LastKeys: f0 C(1), fkey C(10), fvalue C(50))
                        using (var cmd = new OleDbCommand( $"INSERT INTO {tab} (f0, fkey, fvalue) VALUES (' ', 'FDA01ZAS', ?)", c ))
                        {
                            cmd.Parameters.AddWithValue( "v", fda01 );
                            cmd.ExecuteNonQuery();
                        }
                }
                return true;
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Provedení do zásobníku" );
                return false;
            }
        }

        /// <summary> VFP xLastKey('FDA01ZAS') - provedeni v zasobniku (prazdne = zasobnik je prazdny nebo nedostupny) </summary>
        public static string ZeZasobniku()
        {
            try
            {
                string soubor = SouborLastKeys;
                if (!System.IO.File.Exists( soubor ))
                    return "";
                using (var c = new OleDbConnection( $"Provider=VFPOLEDB.1;Data Source={System.IO.Path.GetDirectoryName( soubor )};Collating Sequence=MACHINE" ))
                {
                    c.Open();
                    using (var cmd = new OleDbCommand( $"SELECT fvalue FROM {System.IO.Path.GetFileNameWithoutExtension( soubor )} WHERE ALLTRIM(fkey) == 'FDA01ZAS'", c ))
                        return (Convert.ToString( cmd.ExecuteScalar() ) ?? "").Trim();
                }
            }
            catch
            {
                return "";
            }
        }

        #endregion
    }
}
