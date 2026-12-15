// Zabiracky vykovku - prevod VFP VME19_ZAB_00 .. VME19_ZAB_15 (rezim zabiracky formulare VME19)
//   zabiracka (VFP tmz1 / DDM) = prurez D kruhovy / Q kvadrat / H 8-hran a jeho rozmer; pro kazdy kresleny modul se spocte
//   zabiraci delka (VFP tmz2 / DDN, ZAB_02) a moduly se klikanim sdruzuji do useku (VFP tmz3, ZAB_04)
//   fvyb modulu: 0 samostatny usek, 1 spojit s predchozim / nasledujicim (1 a 3), 3 zacatek nove spojene skupiny, 2 vyrazeny
//   C# oproti VFP: novy klic zabiracky (FDM01) az pri ulozeni (VFP bral citac uz pri zalozeni), useky se skladaji jednim
//   pravidlem pro zadavani i seznam (VFP ZAB_07 neznal fvyb 3 a nektere kombinace vynechaval)
using JisResources;
using JisResources.Sources;
using System;
using System.Collections.Generic;
using System.Linq;

namespace JISVYK.VykovekUtility
{
    /// <summary> usek zabiracky - spojene moduly (VFP cursor tmz3) </summary>
    public class ZabirackaUsek
    {
        /// <summary> klic prvniho modulu useku </summary>
        public string FKey { get; set; } = "";
        /// <summary> leva souradnice v pixelech nacrtu (VFP fleft) </summary>
        public int FLeft { get; set; }
        /// <summary> sirka v pixelech nacrtu (VFP fwidth) </summary>
        public int FWidth { get; set; }
        public int FDelka { get; set; }
        public int FHmot { get; set; }
        public string FVyb { get; set; } = "";
    }

    /// <summary> modul zabiracky s polohou v nacrtu (VFP tmz2 fleft / fwidth) </summary>
    public class ZabirackaModulPoloha
    {
        public ZabirackaModul Modul { get; set; }
        public int FLeft { get; set; }
        public int FWidth { get; set; }
    }

    public partial class Vykovek
    {
        /// <summary> moduly posledniho nacrtu (VFP cursor moduly) - FX / FL v pixelech, nastavuje priprava nacrtu </summary>
        public List<Modul> ModulyNacrtu { get; set; } = new List<Modul>();

        /// <summary> prave zobrazena / zadavana zabiracka (VFP tmq.fz0 -> tmz1) </summary>
        public Zabiracka AktualniZabiracka { get; private set; }

        /// <summary> prurezy zabiracky (TA1 VYK_ZAB: D kruhovy, Q kvadrat, H 8-hran) </summary>
        public static List<Polozka> ZabirackyPrurezy() => Ciselnik( "VYK_ZAB" );

        /// <summary> VFP VME19_CMD012 fvisible - rezim zabiracky: zadany typ vykovku a norma </summary>
        public bool LzeZabiracky => Tmx.FDE01.Trim().Length > 0 && Tmx.FDH02.Length > 0;

        /// <summary> VFP VME19_03 #020 "Uložit zabíračky" - jen ulozene provedeni </summary>
        public bool LzeUlozitZabiracky => JeUlozeneProvedeni && Hlavicka.FDA01.Length > 0;

        static int citacZabiracek;

        /// <summary> uzavrene zabiracky v poradi (VFP ZAB_07 - fstav = 2) </summary>
        public List<Zabiracka> UzavreneZabiracky => Zabiracky.Where( z => z.Uzavrena ).OrderBy( z => z.Fz1, StringComparer.Ordinal ).ToList();

        /// <summary> moduly zabiracky v poradi FDN01 </summary>
        public List<ZabirackaModul> ModulyZabiracky(Zabiracka z)
            => z == null ? new List<ZabirackaModul>() : ZabirackyModuly.Where( m => m.Fz0 == z.Fz0 ).OrderBy( m => m.Fz2, StringComparer.Ordinal ).ToList();

        /// <summary>
        /// VFP VME19_ZAB_01 - nova zabiracka: neni-li zadavana (stav 1), zalozi ji (docasny klic, poradi = pocet + 1) a nastavi jako aktualni
        /// </summary>
        public void NovaZabiracka()
        {
            Zabiracka z = Zabiracky.FirstOrDefault( x => !x.Uzavrena );
            if (z == null)
            {
                z = new Zabiracka { Fz0 = $"#Z{++citacZabiracek % 1000:000}", Fz1 = (Zabiracky.Count + 1).ToString( "00" ), FStav = "1" };
                Zabiracky.Add( z );
            }
            AktualniZabiracka = z;
        }

        /// <summary> VFP VME19_ZAB_09 - vyber zabiracky (combo cislo): uzavrena se zobrazi, jinak zadavana </summary>
        public void VyberZabiracku(Zabiracka z)
        {
            if (z == null || !Zabiracky.Contains( z ))
                NovaZabiracka();
            else
                AktualniZabiracka = z;
        }

        /// <summary> VFP VME19_CBO001 fvalid -> ZAB_06 '0': zmena prurezu zrusi spoctene delky zadavane zabiracky </summary>
        public void ZmenPrurez(string typ)
        {
            var z = AktualniZabiracka;
            if (z == null || z.FTyp == typ)
                return;
            z.FTyp = typ ?? "";
            ZabirackyModuly.RemoveAll( m => m.Fz0 == z.Fz0 );
            Zmeneno = true;
        }

        /// <summary> rozmer A / D a B zabiracky (VFP TXT018 / TXT019) </summary>
        public void ZmenRozmer(int fa, int fb)
        {
            var z = AktualniZabiracka;
            if (z == null || (z.FA == fa && z.FB == fb))
                return;
            z.FA = fa;
            z.FB = fb;
            Zmeneno = true;
        }

        /// <summary>
        /// VFP VME19_ZAB_02 - zabiraci delky: pro kazdy kresleny modul (moduly.fl &gt; 0, poradi FSort) z hmotnosti modulu (tmv.fhmot * fdgpz)
        /// a prurezu zabiracky; delky zaokrouhleny na 5 mm (xRound5). Vraci false = neni zadan prurez.
        /// </summary>
        public bool VypocetZabiracky()
        {
            var z = AktualniZabiracka;
            if (z == null || z.FTyp.Trim().Length == 0 || z.FA == 0 || (z.FTyp == "Q" && z.FB == 0))
                return false;
            ZabirackyModuly.RemoveAll( m => m.Fz0 == z.Fz0 );
            int ni = 0;
            foreach (Modul k in ModulyNacrtu.Where( k => k.FL > 0 ).OrderBy( k => k.FSort, StringComparer.Ordinal ))
            {
                Modul m = Moduly.FirstOrDefault( x => x.FKey == k.FKey );
                if (m == null)
                    continue;
                double nhmot = m.FHmot * m.FDgPz;
                double nlen = 0;
                switch (z.FTyp)
                {
                    case "D":
                        if (m.FDk > 0)
                        {
                            // objem - 5 %
                            nhmot = ((double)m.FAk * m.FAk * m.FLk * m.FDgPz - (double)m.FDk * m.FDk * m.FLk * .95) * 6.16 * 1e-6;
                            nlen = PodilZab( nhmot * 1e6, ((double)z.FA * z.FA - (double)m.FDk * m.FDk) * 6.16 );
                        }
                        else
                            nlen = PodilZab( nhmot * 1e6, (double)z.FA * z.FA * 6.16 );
                        break;
                    case "Q":
                        nlen = PodilZab( nhmot * 1e6, (double)z.FA * z.FB * 7.85 );
                        break;
                    case "H":       // osmihran
                        nlen = PodilZab( nhmot * 1e6, (double)z.FA * z.FA * 6.5 );
                        break;
                }
                ni++;
                ZabirackyModuly.Add( new ZabirackaModul
                {
                    FKey = m.FKey,
                    Fz0 = z.Fz0,
                    Fz1 = z.Fz1,
                    Fz2 = ni.ToString( "00" ),
                    FVyb = "0",
                    FDelka = Round5( nlen ),
                    FHmot = Vfp.N( nhmot )      // DDN.FDN04 int
                } );
            }
            Zmeneno = true;
            return true;
        }

        /// <summary> deleni s ochranou proti nule / zapornemu jmenovateli (dira vetsi nez prurez) - VFP by skoncil chybou </summary>
        static double PodilZab(double citatel, double jmenovatel) => jmenovatel > 0 ? citatel / jmenovatel : 0;

        /// <summary>
        /// VFP VME19_ZAB_04 - klik na modul aktualni zabiracky: leve tlacitko = spojit (1), se Shift = zacatek nove spojene skupiny (3),
        /// prave tlacitko = vyradit (2); opakovany stejny klik vraci modul na samostatny (0)
        /// </summary>
        public void KlikNaModulZabiracky(string fkey, bool pravy, bool shift)
        {
            var z = AktualniZabiracka;
            ZabirackaModul zm = z == null ? null : ZabirackyModuly.FirstOrDefault( m => m.Fz0 == z.Fz0 && m.FKey == fkey );
            if (zm == null)
                return;
            string cpar = pravy ? "2" : shift ? "3" : "1";      // VFP shift + prave = '4' se nikde nezpracovava - zde jako prave
            zm.FVyb = zm.FVyb == cpar ? "0" : cpar;
            Zmeneno = true;
        }

        /// <summary> VFP txtVkota (editovatelna delka modulu) - rucni uprava vypoctene zabiraci delky modulu aktualni zabiracky </summary>
        public bool ZmenDelkuModuluZabiracky(string fkey, int delka)
        {
            var z = AktualniZabiracka;
            ZabirackaModul zm = z == null ? null : ZabirackyModuly.FirstOrDefault( m => m.Fz0 == z.Fz0 && m.FKey == fkey );
            if (zm == null || delka < 0 || zm.FDelka == delka)
                return false;
            zm.FDelka = delka;
            Zmeneno = true;
            return true;
        }

        /// <summary> fvyb modulu aktualni zabiracky (pro vraceni prvniho kliku pri dvojkliku) </summary>
        public string VybModuluZabiracky(string fkey)
        {
            var z = AktualniZabiracka;
            return (z == null ? null : ZabirackyModuly.FirstOrDefault( m => m.Fz0 == z.Fz0 && m.FKey == fkey ))?.FVyb;
        }

        public void NastavVybModuluZabiracky(string fkey, string fvyb)
        {
            var z = AktualniZabiracka;
            ZabirackaModul zm = z == null ? null : ZabirackyModuly.FirstOrDefault( m => m.Fz0 == z.Fz0 && m.FKey == fkey );
            if (zm != null && fvyb != null)
                zm.FVyb = fvyb;
        }

        /// <summary> moduly zabiracky s polohou v nacrtu - VFP ZAB_02 / ZAB_12: od X prvniho modulu, sirka = kreslena delka modulu </summary>
        public List<ZabirackaModulPoloha> PolohyModulu(Zabiracka z)
        {
            var l = new List<ZabirackaModulPoloha>();
            var nacrt = ModulyNacrtu.GroupBy( k => k.FKey ).ToDictionary( g => g.Key, g => g.First() );
            int nleft = int.MinValue;
            foreach (ZabirackaModul zm in ModulyZabiracky( z ))
            {
                nacrt.TryGetValue( zm.FKey, out Modul k );
                if (nleft == int.MinValue)
                    nleft = k?.FX ?? 0;
                int w = k?.FL ?? 0;
                l.Add( new ZabirackaModulPoloha { Modul = zm, FLeft = nleft, FWidth = w } );
                nleft += w;
            }
            return l;
        }

        /// <summary>
        /// VFP VME19_ZAB_04 / ZAB_07 - useky zabiracky: 0 a 3 zacinaji novy usek, 1 se pripoji k predchozimu 1 / 3 (jinak novy), 2 se vynecha;
        /// delky a hmotnosti spojenych modulu se sectou
        /// </summary>
        public List<ZabirackaUsek> UsekyZabiracky(Zabiracka z)
        {
            var l = new List<ZabirackaUsek>();
            string cvyb = " ";
            ZabirackaUsek posl = null;
            foreach (ZabirackaModulPoloha p in PolohyModulu( z ))
            {
                string fvyb = p.Modul.FVyb;
                if (fvyb == "1" && (cvyb == "1" || cvyb == "3") && posl != null)
                {
                    posl.FDelka += p.Modul.FDelka;
                    posl.FWidth += p.FWidth;
                    posl.FHmot += p.Modul.FHmot;
                }
                else if (fvyb == "0" || fvyb == "1" || fvyb == "3")
                {
                    posl = new ZabirackaUsek { FKey = p.Modul.FKey, FLeft = p.FLeft, FWidth = p.FWidth, FDelka = p.Modul.FDelka, FHmot = p.Modul.FHmot, FVyb = fvyb };
                    l.Add( posl );
                }
                cvyb = fvyb;
            }
            return l;
        }

        /// <summary>
        /// VFP VME19_ZAB_14 '1' - barvy modulu nacrtu podle aktualni zabiracky: vyrazeny (2) sede, spojeny (1) nebo tensi nez nejvetsi
        /// nevyrazeny modul cervene, ostatni modre; moduly mimo zabiracku cerne
        /// </summary>
        public Dictionary<string, int> BarvyModuluZabiracky()
        {
            var d = new Dictionary<string, int>();
            var z = AktualniZabiracka;
            var mz = ModulyZabiracky( z );
            if (mz.Count == 0)
                return d;
            var tmv = Moduly.GroupBy( m => m.FKey ).ToDictionary( g => g.Key, g => g.First() );
            int FAk(string k) => tmv.TryGetValue( k, out Modul m ) ? m.FAk : 0;
            var nevyrazene = mz.Where( m => m.FVyb != "2" ).ToList();
            int fmax = nevyrazene.Count == 0 ? 0 : nevyrazene.Max( m => FAk( m.FKey ) );
            foreach (ZabirackaModul m in mz)
                d[ m.FKey ] = m.FVyb == "2" ? 5 : (m.FVyb == "1" || FAk( m.FKey ) < fmax) ? 1 : 2;
            return d;
        }

        /// <summary> VFP VME19_ZAB_10 - "uložit tuto zabíračku" (pracovni - uzavre ji) a zalozi novou </summary>
        public bool UzavritZabiracku()
        {
            var z = AktualniZabiracka;
            if (z == null || UsekyZabiracky( z ).Count == 0)
                return false;
            z.FStav = "2";
            Zmeneno = true;
            NovaZabiracka();
            return true;
        }

        /// <summary>
        /// VFP VME19_ZAB_08 / ZAB_05 - vymaze zabiracku (null = vsechny), precisluje poradi a zalozi novou
        /// </summary>
        public void SmazZabiracku(Zabiracka z)
        {
            if (z == null)
            {
                Zmeneno |= Zabiracky.Count > 0;
                Zabiracky.Clear();
                ZabirackyModuly.Clear();
            }
            else
            {
                Zabiracky.Remove( z );
                ZabirackyModuly.RemoveAll( m => m.Fz0 == z.Fz0 );
                Zmeneno = true;
            }
            // precisluje poradi (VFP ZAB_05 - uzavrene i zadavana podle fz1)
            int ni = 0;
            foreach (Zabiracka x in Zabiracky.OrderBy( x => x.Fz1, StringComparer.Ordinal ).ToList())
            {
                x.Fz1 = (++ni).ToString( "00" );
                foreach (ZabirackaModul m in ZabirackyModuly.Where( m => m.Fz0 == x.Fz0 ))
                    m.Fz1 = x.Fz1;
            }
            AktualniZabiracka = null;
            NovaZabiracka();
        }

        /// <summary> VFP VME19_ZAB_13 - znovu nacte ulozene zabiracky provedeni (predlohy) a zalozi novou </summary>
        public void ZnovuNactiZabiracky()
        {
            AktualniZabiracka = null;
            if (FDA01Nacteno.Length > 0)
                NactiZabiracky( FDA01Nacteno );
            else
            {
                Zabiracky.Clear();
                ZabirackyModuly.Clear();
            }
            NovaZabiracka();
        }

        /// <summary> nove (docasne) klice uzavrenych zabiracek -&gt; FDM01 z citace DA0 (VFP _XGENKEY 'FDM01' pri zalozeni) </summary>
        void KliceNovychZabiracek(Dictionary<string, string> noveZab)
        {
            foreach (Zabiracka z in Zabiracky.Where( z => z.Uzavrena && JeNovyKlic( z.Fz0 ) && !noveZab.ContainsKey( z.Fz0 ) )
                                             .OrderBy( z => z.Fz1, StringComparer.Ordinal ))
                noveZab[ z.Fz0 ] = KliceDbf.GenKey( "FDM01" );
        }

        /// <summary>
        /// VFP VME19_03 #020 -> VME19_ZAB_11 - ulozi jen zabiracky k ulozenemu provedeni (kontrola ZAB_15 '2' - nesoulad = nelze ulozit)
        /// <br>C#: nove moduly s docasnym klicem jeste nejsou v databazi - zabiracky se pak ukladaji jen s celym vykovkem</br>
        /// </summary>
        public bool UlozJenZabiracky()
        {
            if (!LzeUlozitZabiracky)
                return false;
            if (Moduly.Any( m => JeNovyKlic( m.FKey ) ))
            {
                Zprava( "Výkovek má nové neuložené moduly.\nZabíračky lze uložit jen společně s výkovkem (uložit výkovek)." );
                return false;
            }
            if (KontrolaZabiracek( zUlozeniVykovku: false ) != 3)
                return false;
            string fda01 = Hlavicka.FDA01;
            string ukey = (Goa.Ukey ?? "").Trim();
            var noveZab = new Dictionary<string, string>();
            try
            {
                KliceNovychZabiracek( noveZab );
                using (var tr = SpravaDat.Transakce())
                {
                    UlozZabiracky( fda01, ukey, new Dictionary<string, string>(), noveZab );
                    if (TestPredPotvrzenim != null && !TestPredPotvrzenim( fda01 ))
                        throw new JisException( "" );       // testovaci harness: transakce se vrati
                    tr.Commit();
                }
            }
            catch (JisException ex)
            {
                if (!string.IsNullOrEmpty( ex.Text ))
                    Msg.Err( ex.Text, id: "Uložení zabíraček" );
                return false;
            }
            catch (Exception ex)
            {
                Msg.Err( ex, id: "Uložení zabíraček - nebyly uloženy" );
                return false;
            }
            foreach (Zabiracka z in Zabiracky)
                if (noveZab.TryGetValue( z.Fz0, out string k ))
                {
                    foreach (ZabirackaModul m in ZabirackyModuly.Where( m => m.Fz0 == z.Fz0 ))
                        m.Fz0 = k;
                    z.Fz0 = k;
                }
            return true;
        }
    }
}
