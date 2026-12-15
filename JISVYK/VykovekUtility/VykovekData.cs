using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace JISVYK.VykovekUtility
{
    /// <summary>
    /// zahlavi vykovku - VFP cursor tmp (VME19_01WHERE + VME19_01TMP): vykres D8, provedeni DDA, BC D2 / zakazka D1 / ZAKAZ, priznaky postupu D7 06H / 06K
    /// </summary>
    public class HlavickaVykovku
    {
        public string FDA01 { get; set; } = "";
        public string F224 { get; set; } = "";
        public string F101 { get; set; } = "";
        public string F102 { get; set; } = "";
        public string F105 { get; set; } = "";
        public string F201 { get; set; } = "";
        public string F202 { get; set; } = "";
        public string F203 { get; set; } = "";
        public int F204 { get; set; }
        /// <summary> provedeni vykovku (DDA.F213, '??' = dosud neulozene) </summary>
        public string F213 { get; set; } = "";
        /// <summary> provedeni prirazene k BC (D2.F213) </summary>
        public string F213X { get; set; } = "";
        public string F250 { get; set; } = "";
        /// <summary> cislo vykresu D8.F802 </summary>
        public string F802 { get; set; } = "";
        public string F803 { get; set; } = "";
        public string F804 { get; set; } = "";
        public string F500 { get; set; } = "";
        /// <summary> postup ma PTZ (D7 F701 06H) </summary>
        public string FPtz { get; set; } = "";
        /// <summary> postup ma nakovky (D7 F701 06K) </summary>
        public string FNak { get; set; } = "";
        /// <summary> zakaznik (ZAKAZ.FNAZEV) </summary>
        public string FNazev { get; set; } = "";
        public string FMisto { get; set; } = "";
        public string Stat { get; set; } = "";
        /// <summary> 'P' = toto provedeni je prirazeno k BC </summary>
        public string FD2 { get; set; } = "";
    }

    /// <summary>
    /// ridici udaje vykovku - VFP cursor tmx (VME19_01TMX, VME19_READ): DDA + tvarove zatrideni DDF + tvar DDE + norma DDH
    /// </summary>
    public class RidiciUdaje
    {
        public string FNacrt { get; set; } = "";
        /// <summary> tvarove zatrideni (DDF.FDF01): 01 podelne, 90 rucne ... </summary>
        public string FDF01 { get; set; } = "";
        public string FDF05 { get; set; } = "";
        public string FDF06 { get; set; } = "";
        public string FVicekus { get; set; } = "";
        /// <summary> '1' = vykovek je spocitan (nacten z DDA) </summary>
        public string FIsVypocet { get; set; } = "";
        public string FIsPtz { get; set; } = "";
        public string FIsNak { get; set; } = "";
        public string FNakText { get; set; } = "";
        public string FPtzText { get; set; } = "";
        public string FSkup { get; set; } = "";
        public string FDG01 { get; set; } = "";
        /// <summary> typ vykovku (DDE.FDE01) </summary>
        public string FDE01 { get; set; } = "";
        public string FTypText1 { get; set; } = "";
        public string FTypText2 { get; set; } = "";
        public string FZkr { get; set; } = "";
        public string FPtz { get; set; } = "";
        public string FDH01 { get; set; } = "";
        /// <summary> norma (DDH.FDH02) </summary>
        public string FDH02 { get; set; } = "";
        public string FDH03 { get; set; } = "";
        public string FDH04 { get; set; } = "";
        public string FDH05 { get; set; } = "";
        public string FDH06 { get; set; } = "";
        public int FPocMod { get; set; }
        public int FPocNak { get; set; }
        /// <summary> osa vykovku V / S (DDF.FDF08) </summary>
        public string FOsa { get; set; } = "";
        public string FModuly { get; set; } = "";
        public string FModNak { get; set; } = "";
        public string FTvar { get; set; } = "";
        /// <summary> tvary modulu vykovku (DDD.FDD01 za sebou) </summary>
        public string FListMod { get; set; } = "";
        /// <summary> typy nakovku za sebou </summary>
        public string FListNak { get; set; } = "";
        public int FXPrid { get; set; }
        public double FXTolP { get; set; }
        public double FXTolM { get; set; }
        public int FXPrid_D { get; set; }
        public double FXTolP_D { get; set; }
        public double FXTolM_D { get; set; }
        public int FXRucne { get; set; }
        /// <summary> delka cista / kovana a tolerance </summary>
        public int F40C { get; set; }
        public int F40K { get; set; }
        public int F40TP { get; set; }
        public int F40TM { get; set; }
        /// <summary> PTZ (DDA.FDA04) </summary>
        public int F1826 { get; set; }
        /// <summary> jako vicekus A/N (DDA.FDA03) </summary>
        public string F1829 { get; set; } = "";
        public string F1830 { get; set; } = "";
        /// <summary> hmotnost vypoctena / kovana / spotrebni / nakovku (DDA.FDA10 - FDA13) </summary>
        public int F1926 { get; set; }
        public int F1927 { get; set; }
        public int F1928 { get; set; }
        public int F1929 { get; set; }
        public string FDA50 { get; set; } = "";
        public string FDA51 { get; set; } = "";
        /// <summary> matrice c. 1 / 2 </summary>
        public string FDA52 { get; set; } = "";
        public string FDA53 { get; set; } = "";
        public string FDA54 { get; set; } = "";
        public string FDA55 { get; set; } = "";
        public string FDA56 { get; set; } = "";
        /// <summary> autor a datum posledni zmeny provedeni (DDA.FDA30 / FDA31) - jen zobrazeni </summary>
        public string FDA30 { get; set; } = "";
        public DateTime? FDA31 { get; set; }

        // --- editace (VFP tmx) ---
        /// <summary> oprava existujiciho modulu (VFP tmx.fmodify - VME19_MODUL pctyp '3') </summary>
        public bool FModify { get; set; }
        /// <summary> puvodni tvarove zatrideni pred zmenou v combu (VFP tmx.fdf01x) </summary>
        public string FDF01X { get; set; } = "";
        /// <summary> VFP tmx.ftusla </summary>
        public int FTusla { get; set; }

        // --- vypocty (VFP tmx, VME19_A_HMOTNOST / A_ROZMERY_OK / A_POMERY) ---
        /// <summary> VFP tmx.fpolptz - '1' = hmotnost z poloviny PTZ (Vitkovice); ve VME19 se neplni </summary>
        public string FPolPtz { get; set; } = "";
        /// <summary> VFP tmx.f04h - nejvetsi kovany prumer v dm (N(6,2)) </summary>
        public double F04H { get; set; }
        /// <summary> VFP tmx.f05h - kovana dira prvniho modulu v dm (N(6,2)) </summary>
        public double F05H { get; set; }
        /// <summary> VFP tmx.f26h - ve VME19 se neplni (N(6,2)) </summary>
        public double F26H { get; set; }
        /// <summary> VFP tmx.f40h - celkova kovana delka v dm (N(6,2)) </summary>
        public double F40H { get; set; }
        /// <summary> VFP tmx.fax - kovany prumer (jen u jedineho modulu) pro tvarovou kontrolu </summary>
        public int FAX { get; set; }
        /// <summary> VFP tmx.fbx </summary>
        public int FBX { get; set; }
        /// <summary> VFP tmx.flx - kovana delka (jen u jedineho modulu) pro tvarovou kontrolu </summary>
        public int FLX { get; set; }
        /// <summary> VFP tmx.fdx - kovana dira prvniho modulu pro tvarovou kontrolu </summary>
        public int FDX { get; set; }
        /// <summary> VFP tmx.f26x </summary>
        public int F26X { get; set; }
        /// <summary> VFP tmx.f40x - celkova kovana delka </summary>
        public int F40X { get; set; }
        /// <summary> VFP tmx.fdad - odpoved na dotaz zruseni diry (1 zrusit, 2 ponechat, 0 neptano) </summary>
        public int FDad { get; set; }

        /// <summary> kopie ridicich udaju (zaloha VFP _tmx) </summary>
        public RidiciUdaje Kopie() => (RidiciUdaje)MemberwiseClone();
    }

    /// <summary>
    /// radek mrizky modulu - VFP cursor tmw (VME19_01TMW, plni VME19_A_SLOUPCE): radek = udaj, sloupec = modul
    /// </summary>
    public class RadekMrizky
    {
        /// <summary> VFP tmw.ffld </summary>
        public string Pole { get; set; } = "";
        /// <summary> VFP tmw.f0 - barva: 1 ciste (modra), 2 kovane (cervena), 3 / 4 (fialova), 9 skryty </summary>
        public string Skupina { get; set; } = "";
        /// <summary> popis radku (VFP tmw.fw00) </summary>
        public string Popis { get; set; } = "";
        /// <summary> radek jen pro tvary modulu (VFP tmw.ftyp, prazdny = vzdy) </summary>
        public string Tvary { get; set; } = "";
        /// <summary> hodnota pro kazdy modul (VFP fw01 - fw20) </summary>
        public List<string> Hodnoty { get; } = new List<string>();
    }

    /// <summary>
    /// vykovek - nacteni (VFP VME19 init: VME19_01WHERE, VME19_01TMP, VME19_READ, VME19_READ01, VME19_A_MODULY, VME19_A_SLOUPCE)
    /// </summary>
    public partial class Vykovek
    {
        /// <summary> dotaz Ano/Ne uzivateli (VFP xAno) - nastavuje UI; bez UI = true </summary>
        public Func<string, bool> Otazka { get; set; } = s => true;
        /// <summary> zprava uzivateli (VFP xOk) - nastavuje UI </summary>
        public Action<string> Zprava { get; set; } = s => { };

        public HlavickaVykovku Hlavicka { get; set; } = new HlavickaVykovku();
        public RidiciUdaje Tmx { get; set; } = new RidiciUdaje();
        /// <summary> moduly a nakovky v poradi FSort (VFP tmv) </summary>
        public List<Modul> Moduly { get; set; } = new List<Modul>();
        public CelkoveRozmery CelkR { get; set; } = new CelkoveRozmery();
        /// <summary> klic nacteneho provedeni (DDA.FDA01); u noveho provedeni ze zasobniku klic predlohy </summary>
        public string FDA01Nacteno { get; set; } = "";

        #region <<< Nacteni >>>

        /// <summary>
        /// nacte vykovek podle parametru volani (VFP VME19_00xCALL -> tmq): f201 BC, f224 vykres, fda01 provedeni, fda01z predloha ze zasobniku
        /// <br>oprava (foprava) = existuje provedeni nebo predloha - nacte DDA/DDK, jinak novy (prazdny) vykovek k vykresu / BC</br>
        /// </summary>
        public static Vykovek Nacti(string f201, string f224, string fda01, string fda01z)
        {
            f201 = (f201 ?? "").Trim();
            f224 = (f224 ?? "").Trim();
            fda01 = (fda01 ?? "").Trim();
            fda01z = (fda01z ?? "").Trim();

            var v = new Vykovek();
            v.Hlavicka = NactiHlavicku( f201, f224, fda01 );
            if (v.Hlavicka == null)
                return null;

            // VME19_01TMX: priznaky PTZ a nakovku z postupu (D7 06H / 06K)
            var h = v.Hlavicka;
            v.Tmx.FIsPtz = h.FPtz;
            v.Tmx.FPtzText = h.FPtz == "A" ? "Ano" : h.FPtz == "N" ? "Ne" : "";
            v.Tmx.FIsNak = h.FNak;
            v.Tmx.FNakText = h.FNak == "A" ? "Ano" : h.FNak == "N" ? "Ne" : "";
            v.Tmx.F1830 = h.F203 == "V" ? "V" : "";

            // VME19 init: IF tmq.foprava -> VME19_READ (cfda01 = tmp.fda01, jinak predloha ze zasobniku)
            string klic = h.FDA01.Length > 0 ? h.FDA01 : fda01z;
            if (klic.Length > 0)
                v.NactiProvedeni( klic );
            v.NaplnModuly();
            return v;
        }

        /// <summary> VFP VME19_01WHERE + VME19_01TMP </summary>
        static HlavickaVykovku NactiHlavicku(string f201, string f224, string fda01)
        {
            string from, join, where;
            var par = new Dictionary<string, object> { { "f201", f201 }, { "f224", f224 }, { "fda01", fda01 } };
            if (f201.Length > 0 && fda01.Length == 0)
            {
                from = "d2";
                join = "JOIN d8 ON d8.f224 = d2.f224 JOIN d1 ON d1.f101 = d2.f101 JOIN zakaz ON zakaz.f103 = d1.f103 LEFT JOIN dda ON dda.fda01 = '!!!!!'";
                where = "d2.f201 = @f201";
            }
            else if (f201.Length > 0)
            {
                from = "d2";
                join = "JOIN d8 ON d8.f224 = d2.f224 JOIN d1 ON d1.f101 = d2.f101 JOIN zakaz ON zakaz.f103 = d1.f103 JOIN dda ON dda.fda01 = @fda01";
                where = "d2.f201 = @f201";
            }
            else if (fda01.Length > 0)
            {
                from = "dda";
                join = "JOIN d8 ON d8.f224 = dda.f224 LEFT JOIN d2 ON d2.f101 = '!!!!!' LEFT JOIN d1 ON d1.f101 = '!!!!!' LEFT JOIN zakaz ON zakaz.f103 = '!!!'";
                where = "dda.fda01 = @fda01";
            }
            else if (f224.Length > 0)
            {
                from = "d8";
                join = "LEFT JOIN dda ON dda.f224 = '!!!!' LEFT JOIN d2 ON d2.f101 = '!!!!!' LEFT JOIN d1 ON d1.f101 = '!!!!!' LEFT JOIN zakaz ON zakaz.f103 = '!!!'";
                where = "d8.f224 = @f224";
            }
            else
            {
                from = "d8";
                join = "LEFT JOIN dda ON dda.f224 = '!!!!' LEFT JOIN d2 ON d2.f101 = '!!!!!' LEFT JOIN d1 ON d1.f101 = '!!!!!' LEFT JOIN zakaz ON zakaz.f103 = '!!!'";
                where = "1 = 2";
            }
            join += " LEFT JOIN d12 ON d12.f1202 = d2.f201 AND d12.f1201 = '02'"
                  + " LEFT JOIN d7 AS d7_1 ON d7_1.f0 = ' ' AND d7_1.f500 = d12.f500 AND d7_1.f701 = '06H'"
                  + " LEFT JOIN d7 AS d7_2 ON d7_2.f0 = ' ' AND d7_2.f500 = d12.f500 AND d7_2.f701 = '06K'";

            string sql = $@"SELECT
                    ISNULL(dda.fda01, '') AS fda01, ISNULL(d8.f224, '') AS f224, ISNULL(d1.f101, '') AS f101, ISNULL(d1.f102, '') AS f102,
                    ISNULL(dbo.QE(d1.f105), '') AS f105, ISNULL(d2.f201, '') AS f201, ISNULL(d2.f202, '') AS f202, ISNULL(d2.f203, '') AS f203,
                    ISNULL(d2.f204, 0) AS f204, ISNULL(dda.f213, '??') AS f213, ISNULL(d2.f213, '') AS f213x, ISNULL(d2.f250, '') AS f250,
                    ISNULL(d8.f802, '') AS f802, ISNULL(d8.f803, '') AS f803, ISNULL(d8.f804, '') AS f804, ISNULL(d12.f500, '') AS f500,
                    ISNULL(d7_1.f702, '') AS fptz, ISNULL(d7_2.f702, '') AS fnak,
                    ISNULL(zakaz.fnazev, '') AS fnazev, ISNULL(zakaz.fmisto, '') AS fmisto, ISNULL(zakaz.stat, '') AS stat
                FROM {from} {join}
                WHERE {where}";
            DataTable t = Dotaz( "VYK_TMP", sql, par );
            if (t == null)
                return null;
            var h = new HlavickaVykovku();
            if (t.Rows.Count == 0)
            {
                // VFP: INSERT INTO tmp (fptz, fnak) VALUES ('N','N')
                h.FPtz = "N";
                h.FNak = "N";
                h.F213 = "";
                return h;
            }
            DataRow r = t.Rows[ 0 ];
            h.FDA01 = S( r, "fda01" );
            h.F224 = S( r, "f224" );
            h.F101 = S( r, "f101" );
            h.F102 = S( r, "f102" );
            h.F105 = S( r, "f105" );
            h.F201 = S( r, "f201" );
            h.F202 = S( r, "f202" );
            h.F203 = S( r, "f203" );
            h.F204 = I( r, "f204" );
            h.F213 = S( r, "f213" );
            h.F213X = S( r, "f213x" );
            h.F250 = S( r, "f250" );
            h.F802 = S( r, "f802" );
            h.F803 = S( r, "f803" );
            h.F804 = S( r, "f804" );
            h.F500 = S( r, "f500" );
            h.FPtz = S( r, "fptz" );
            h.FNak = S( r, "fnak" );
            h.FNazev = S( r, "fnazev" );
            h.FMisto = S( r, "fmisto" );
            h.Stat = S( r, "stat" );
            h.FD2 = h.F213.Length > 0 && h.F213 == h.F213X ? "P" : "";
            return h;
        }

        /// <summary>
        /// VFP VME19_READ: ridici udaje z DDA + DDF + DDE + DDH; priznaky PTZ / nakovku / F1830 zustavaji z postupu (tmp)
        /// </summary>
        void NactiProvedeni(string fda01)
        {
            FDA01Nacteno = fda01;
            var x = Tmx;
            DataTable t = Dotaz( "VYK_DDA", "SELECT * FROM dda WHERE fda01 = @fda01", new Dictionary<string, object> { { "fda01", fda01 } } );
            if (t != null && t.Rows.Count > 0)
            {
                DataRow r = t.Rows[ 0 ];
                x.FIsVypocet = "1";
                x.FDE01 = S( r, "fde01" );
                x.FDF01 = S( r, "fdf01" );
                x.FDF01X = x.FDF01;
                x.F1829 = S( r, "fda03" );
                x.F1826 = I( r, "fda04" );
                x.F1926 = I( r, "fda10" );
                x.F1927 = I( r, "fda11" );
                x.F1928 = I( r, "fda12" );
                x.F1929 = I( r, "fda13" );
                x.F40C = I( r, "fda24" );
                x.F40K = I( r, "fda25" );
                x.F40TP = I( r, "fda26" );
                x.F40TM = I( r, "fda27" );
                x.FDH01 = S( r, "fdh01" );
                x.FDH02 = S( r, "fdh02" );
                x.FXPrid = I( r, "fda40" );
                x.FXTolP = D( r, "fda41" );
                x.FXTolM = D( r, "fda42" );
                x.FXPrid_D = I( r, "fda43" );
                x.FXTolP_D = D( r, "fda44" );
                x.FXTolM_D = D( r, "fda45" );
                x.FXRucne = I( r, "fda46" );
                x.FDA50 = S( r, "fda50" );
                x.FDA51 = S( r, "fda51" );
                x.FDA52 = S( r, "fda52" );
                x.FDA53 = S( r, "fda53" );
                x.FDA54 = S( r, "fda54" );
                x.FDA55 = S( r, "fda55" );
                x.FDA56 = S( r, "fda56" );
                x.FDA30 = S( r, "fda30" );
                x.FDA31 = r[ "fda31" ] is DateTime d ? d : (DateTime?)null;
            }
            else
                x.FIsVypocet = "1";     // VFP: UPDATE tmx ... fisvypocet = '1' i bez nalezeneho DDA (hodnoty NULL -> prazdne)

            // tvarove zatrideni
            t = Dotaz( "VYK_DDF", "SELECT * FROM ddf WHERE fdf01 = @fdf01", new Dictionary<string, object> { { "fdf01", x.FDF01 } } );
            if (t != null && t.Rows.Count > 0)
            {
                DataRow r = t.Rows[ 0 ];
                x.FDF05 = S( r, "fdf05" );
                x.FDF06 = S( r, "fdf06" );
                x.FOsa = S( r, "fdf08" );
                x.FTvar = S( r, "fdf09" );
                x.FModuly = S( r, "fdf10" );
                x.FModNak = S( r, "fdf11" );
                x.FPocMod = I( r, "fdf12" );
                x.FPocNak = I( r, "fdf13" );
            }
            // tvar
            t = Dotaz( "VYK_DDE", "SELECT * FROM dde WHERE fde01 = @fde01", new Dictionary<string, object> { { "fde01", x.FDE01 } } );
            if (t != null && t.Rows.Count > 0)
            {
                DataRow r = t.Rows[ 0 ];
                x.FSkup = S( r, "fskup" );
                x.FDG01 = S( r, "fdg01" );
                x.FTypText1 = S( r, "ftext1" );
                x.FTypText2 = S( r, "ftext2" );
                x.FZkr = S( r, "fzkr" );
                x.FPtz = S( r, "fptz" );
                x.FDH01 = S( r, "fdh01" );      // VFP: norma (skupina) podle tvaru prepise hodnotu z DDA
            }
            // norma - text do hlavicky
            t = Dotaz( "VYK_DDH", "SELECT * FROM ddh WHERE fdh01 = CAST(@fdh01 AS char(5)) AND fdh02 = @fdh02",
                new Dictionary<string, object> { { "fdh01", x.FDH01 }, { "fdh02", x.FDH02 } } );
            if (t != null && t.Rows.Count > 0)
            {
                DataRow r = t.Rows[ 0 ];
                x.FDH03 = S( r, "fdh03" );
                x.FDH04 = S( r, "fdh04" );
                x.FDH05 = S( r, "fdh05" );
                x.FDH06 = S( r, "fdh06" );
            }

            NactiModuly( fda01 );
            NactiZabiracky( fda01 );        // VFP VME19 init: VME19_ZAB_12
            // VFP: pro vykovky bez normy (prevedene) dopocita hmotnosti (pro pripadny vypocet zabiracky)
            if ((x.FDA50.Length == 0 || x.FDA50 == "P") && x.FDF01 != "90" && x.FDH02.Length > 0)
                Hmotnost();
        }

        /// <summary> VFP VME19_READ01 - moduly DDK + nakovky DDL </summary>
        void NactiModuly(string fda01)
        {
            const string sql = @"SELECT ddk.*,
                    ISNULL(ddl.fdl02, '') AS fdl02, ISNULL(ddl.fdl03, 0) AS fdl03, ISNULL(ddl.fdl04, '') AS fdl04,
                    ISNULL(ddl.fdl08, 0) AS fdl08, ISNULL(ddl.fdl09, 0) AS fdl09, ISNULL(ddl.fdl10, '') AS fdl10,
                    CAST(ISNULL(ta1_1.fprompt, '') AS char(30)) AS fnak1, CAST(ISNULL(ta1_2.fprompt, '') AS char(30)) AS fnak3,
                    CAST(ISNULL(ta1_1.fa201, '') AS char(6)) AS fnak1da2, CAST(ISNULL(ta1_2.fa201, '') AS char(6)) AS fnak3da2,
                    CAST(ISNULL(ta1_1.fcode, '') AS char(10)) AS ftypn, CAST(ISNULL(ta1_2.fcode, '') AS char(3)) AS fjedn,
                    CAST(ISNULL(ddd.fdd02, '') AS char(15)) AS ftextmod
                FROM ddk
                LEFT JOIN ddl ON ddl.fdk02 = ddk.fdk02 AND ddl.f0 = ' '
                LEFT JOIN ddd ON ddd.fdd01 = ddk.fdd01
                LEFT JOIN ta1 AS ta1_1 ON ta1_1.fsection = CAST('VYK_NAKOVKY' AS char(20)) AND ta1_1.fitem = CAST(ddl.fdl02 AS char(2)) COLLATE CZECH_CS_AI
                LEFT JOIN ta1 AS ta1_2 ON ta1_2.fsection = CAST('VYK_NAKOVKY_J' AS char(20)) AND ta1_2.fitem = CAST(ddl.fdl04 AS char(2)) COLLATE CZECH_CS_AI
                WHERE ddk.fda01 = @fda01 AND ddk.f0 = ' '
                ORDER BY ddk.fdk01";
            DataTable t = Dotaz( "VYK_DDK", sql, new Dictionary<string, object> { { "fda01", fda01 } } );
            Moduly.Clear();
            if (t == null)
                return;

            string sestava = "", sestavaNak = "", modL = "", modP = "";
            int i = 0;
            foreach (DataRow r in t.Rows)
            {
                i++;
                bool nakovek = S( r, "fdk04" ) == "N";
                string fdd01 = S( r, "fdd01" ), fdl02 = S( r, "fdl02" );
                if (!nakovek)
                    sestava += fdd01;
                else
                    sestavaNak += fdl02;
                // VFP: cnak = TRIM(ftypn)+' '+LTRIM(STR(fdl03))+TRIM(fjedn)
                string nazev = S( r, "ftypn" ) + " " + I( r, "fdl03" ) + S( r, "fjedn" );
                // tvar leveho / praveho krajniho modulu
                if (modL.Length == 0 && !nakovek)
                    modL = fdd01;
                if (!nakovek)
                    modP = fdd01;
                // VFP: LEFT(ftextmod, AT(' ', ftextmod)) - prvni slovo nazvu tvaru (c(15))
                string textMod = Convert.ToString( r[ "ftextmod" ] ?? "" ).PadRight( 15 ).Substring( 0, 15 );
                int mezera = textMod.IndexOf( ' ' );
                textMod = mezera < 0 ? "" : textMod.Substring( 0, mezera + 1 ).Trim();

                var m = new Modul
                {
                    FDK01 = S( r, "fdk01" ),
                    FKey = S( r, "fdk02" ),
                    FSort = i.ToString( "000" ),
                    FOsa = Tmx.FOsa,
                    FTyp = S( r, "fdk03" ),
                    FDD01 = fdd01,
                    FTypNak = fdl02,
                    FTextMod = textMod,
                    FNakovek = nakovek,
                    FNazev = nazev,
                    FTolA = I( r, "fdk10" ),
                    FAc = I( r, "fdk11" ),
                    FAk = I( r, "fdk12" ),
                    FAtp = D( r, "fdk13" ),
                    FAtm = D( r, "fdk14" ),
                    FTolB = I( r, "fdk20" ),
                    FBc = I( r, "fdk21" ),
                    FBk = I( r, "fdk22" ),
                    FBtp = D( r, "fdk23" ),
                    FBtm = D( r, "fdk24" ),
                    FTolL = I( r, "fdk30" ),
                    FTollX = I( r, "fdk30" ) == 1 ? "1" : I( r, "fdk30" ) == -1 ? "2" : "0",
                    FLc = I( r, "fdk31" ),
                    FLk = I( r, "fdk32" ),
                    FLtp = D( r, "fdk33" ),
                    FLtm = D( r, "fdk34" ),
                    FTolD = I( r, "fdk40" ),
                    FDc = I( r, "fdk41" ),
                    FDk = I( r, "fdk42" ),
                    FDtp = D( r, "fdk43" ),
                    FDtm = D( r, "fdk44" ),
                    F2701 = I( r, "fdl08" ),
                    F2702 = fdl02,
                    F2703 = I( r, "fdl03" ),
                    F2704 = S( r, "fdl04" ),
                    F2705 = nakovek ? I( r, "fdk32" ) : 0,
                    F2706 = nakovek ? I( r, "fdk12" ) : 0,
                    F2707 = nakovek ? I( r, "fdk22" ) : 0,
                    F2710 = nakovek ? I( r, "fdl09" ) : 0,
                    FNRucne = S( r, "fdl10" ),
                    FHmot = D( r, "fdk60" ),
                    FNak1 = S( r, "fnak1" ),
                    FNak2 = I( r, "fdl03" ),
                    FNak3 = S( r, "fnak3" ),
                    FNak1DA2 = S( r, "fnak1da2" ),
                    FNak3DA2 = S( r, "fnak3da2" ),
                    FNakHm = I( r, "fdk60" ),
                    FDgPz = D( r, "fdk61" )
                };
                Moduly.Add( m );
            }
            // nakovky prebiraji tvar krajniho modulu (1, 3 = vlevo)
            foreach (Modul m in Moduly.Where( x => x.FNakovek ))
                m.FDD01 = m.F2701 == 1 || m.F2701 == 3 ? modL : modP;
            Tmx.FListMod = sestava;
            Tmx.FListNak = sestavaNak;
        }

        /// <summary>
        /// VFP VME19_A_MODULY: zaseky podelneho vykovku, priznak kresleni, celkove rozmery (CelkR), delka cista / kovana (tmx f40c / f40k)
        /// <br>barevne zvyrazneni noveho / vybraneho modulu (tmq.fclron) se pri nacteni nepouziva (ckey = 'xxxxx')</br>
        /// </summary>
        public void NaplnModuly()
        {
            foreach (Modul m in Moduly)
                m.FZasek = "";
            if (Tmx.FDF01 == "01" && Moduly.Count > 0)
            {
                // podelne
                if (Moduly.Count == 1)
                    Moduly[ 0 ].FZasek = "O";
                else
                {
                    // VFP: preskoci nakovky K / M / O zleva a zprava; pri EOF / BOF zustava na krajnim zaznamu
                    int l = 0;
                    while (l < Moduly.Count && Moduly[ l ].FNakovek && JeV( Moduly[ l ].F2702, "KMO" ))
                        l++;
                    if (l < Moduly.Count)
                        Moduly[ l ].FZasek = "L";
                    int p = Moduly.Count - 1;
                    while (p >= 0 && Moduly[ p ].FNakovek && JeV( Moduly[ p ].F2702, "KMO" ))
                        p--;
                    Moduly[ Math.Max( p, 0 ) ].FZasek = "P";
                }
            }
            foreach (Modul m in Moduly)
            {
                m.FOsa = Tmx.FOsa;
                m.FKresli = Tmx.FDF01 == "90" ? false : !(m.FNakovek && JeV( m.FTypNak, "OKM" ));
                m.FColor = 0;
                m.FFirst = m.FLast = false;
                m.FA = m.FB = m.FL = m.FD = m.FX = 0;
                m.FZkrac = false;
            }
            var c = new CelkoveRozmery();
            if (Moduly.Count > 0)
            {
                var bezNak = Moduly.Where( m => !m.FNakovek ).ToList();
                c.FLk = bezNak.Sum( m => m.FLk );
                c.FLc = bezNak.Sum( m => m.FLc );
                c.FLtp = Tmx.F40TP;
                c.FLtm = Tmx.F40TM;
                Tmx.F40C = c.FLc;
                Tmx.F40K = c.FLk;
                // VFP: UPDATE CelkR ... FROM cursor - prvni modul s dirou
                Modul d = bezNak.FirstOrDefault( m => m.FDk > 0 );
                if (d != null)
                {
                    c.FDc = d.FDc;
                    c.FDtp = Vfp.N( d.FDtp );
                    c.FDtm = Vfp.N( d.FDtm );
                    c.FDk = d.FDk;
                }
            }
            else
            {
                Tmx.F40C = 0;
                Tmx.F40K = 0;
            }
            CelkR = c;
        }

        /// <summary> VFP '$' pro jeden znak: prazdny retezec je v kazdem retezci </summary>
        static bool JeV(string znak, string mnozina) => (znak ?? "").Length == 0 || mnozina.Contains( znak );

        #endregion

        #region <<< Mrizka modulu (VFP VME19_01TMW, VME19_A_SLOUPCE) >>>

        /// <summary>
        /// radky mrizky modulu: popis + hodnota za kazdy modul v poradi FSort (VFP vynechava 2 - 4 sloupce zleva pro nakovky - zde bez mezer)
        /// <br>filtr radku jako VFP: skupina '9' se nezobrazuje, radek s tvary jen pokud vykovek obsahuje modul / nakovek s nekterym z tvaru</br>
        /// </summary>
        public List<RadekMrizky> RadkyMrizky()
        {
            var radky = new List<RadekMrizky>
            {
                R( "3", "00", "   modul", "" ),
                R( "1", "01", " čisté:  D / A", "" ),
                R( "1", "02", " čisté:  D2/ B", "BCPQR" ),
                R( "1", "05", " čisté:  d ", "DGHILMOPQR" ),
                R( "1", "06", " čisté:  L / H", "" ),
                R( "4", "09", " Dél.přídavek", "" ),
                R( "2", "10", " kované:  D / A", "" ),
                R( "2", "13", " kované:  D2/ B", "BCPQRzMKF" ),
                R( "2", "22", " kované:  d ", "DGHILMOPQR" ),
                R( "2", "25", " kované:  L / H ", "" ),
                R( "3", "26", " % hmotnosti    ", "" )
            };
            string seznam = (Tmx.FListMod ?? "") + (Tmx.FListNak ?? "");
            radky = radky.Where( r => r.Tvary.Length == 0 || (Tmx.FListMod ?? "").Length == 0 || seznam.Any( z => r.Tvary.IndexOf( z ) >= 0 ) ).ToList();

            foreach (Modul m in Moduly)
                foreach (RadekMrizky r in radky)
                    r.Hodnoty.Add( Hodnota( m, r.Pole ) );
            return radky;
        }

        static RadekMrizky R(string skupina, string pole, string popis, string tvary)
            => new RadekMrizky { Skupina = skupina, Pole = pole, Popis = popis.Trim(), Tvary = tvary };

        /// <summary> hodnota bunky mrizky (VFP VME19_A_SLOUPCE) </summary>
        static string Hodnota(Modul m, string pole)
        {
            string Z(double x) => Vfp.TransformZ( x, 5 ).Trim();
            string ZT(double x) => Vfp.TransformZ( x, 3 ).Trim();
            string Tol(int k, double tp, double tm) => k == 0 ? "" : $"{Z( k )} +{ZT( tp )} -{ZT( tm )}";
            switch (pole)
            {
                case "00": return m.FNakovek ? m.FNazev.Trim() : m.FTextMod.Trim();
                case "01": return m.FNakovek ? "" : Z( m.FAc );
                case "02": return m.FNakovek ? "" : Z( m.FBc );
                case "05": return m.FNakovek ? "" : Z( m.FDc );
                case "06": return m.FNakovek ? "" : Z( m.FLc );
                case "09": return m.FNakovek ? (m.FNRucne == "R" ? "ručně" : "auto") : (m.FTollX == "1" ? "+" : m.FTollX == "2" ? "-" : "0");
                case "10": return m.FNakovek ? Z( m.FAk ) : Tol( m.FAk, m.FAtp, m.FAtm );
                case "13":
                    if (!m.FNakovek)
                        return Tol( m.FBk, m.FBtp, m.FBtm );
                    return m.F2702 == "M" || m.F2702 == "K" ? Z( m.F2707 ) : Z( m.FBk );
                case "22":
                    if (!m.FNakovek)
                        return Tol( m.FDk, m.FDtp, m.FDtm );
                    return m.F2702 == "M" || m.F2702 == "K" ? "" : Z( m.FDk );
                case "25": return Z( m.FLk );
                case "26": return m.FDgPz == 0 ? "" : m.FDgPz.ToString( "0.00" );
                default: return "";
            }
        }

        #endregion

        #region <<< Pomocne >>>

        internal static DataTable Dotaz(string tabulka, string sql, Dictionary<string, object> parametry = null)
        {
            if (!SpravaDat.DataFromSelect( tabulka, sql, _addProCmd: false, hide: 1, _parametry: parametry ))
                return null;
            return Goa.Table( tabulka );
        }

        /// <summary> text sloupce - jen bez koncovych mezer jako VFP char (klice typu DDE.FDE01 ' 5' maji uvodni mezeru) </summary>
        internal static string S(DataRow r, string sloupec)
            => r.Table.Columns.Contains( sloupec ) && !(r[ sloupec ] is DBNull) ? Convert.ToString( r[ sloupec ] ).TrimEnd() : "";

        internal static int I(DataRow r, string sloupec)
            => r.Table.Columns.Contains( sloupec ) && !(r[ sloupec ] is DBNull) ? Convert.ToInt32( r[ sloupec ] ) : 0;

        internal static double D(DataRow r, string sloupec)
            => r.Table.Columns.Contains( sloupec ) && !(r[ sloupec ] is DBNull) ? Convert.ToDouble( r[ sloupec ] ) : 0;

        #endregion
    }
}
