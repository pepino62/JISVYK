using JISVYK.VykovekUtility;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace JISVYK.Controls
{
    /// <summary> VFP VME19_EXPORT INPUTBOX("Zadejte zvětšení:", "ZOOM", "1.4") </summary>
    static class ZvetseniOkno
    {
        /// <summary> posledni volba zarovnani na rastr (v ramci spusteni programu) </summary>
        static bool posledniRastr = true;

        /// <summary> zvetseni nacrtu pro hrubovaci nacrt; null = zruseno; neplatne nebo vetsi nez 1.6 = 1.4 (jako VFP); rastr = zarovnat na rastr 20 </summary>
        public static double? Zadej(Window vlastnik, double vychozi, out bool rastr)
        {
            var w = DialogPrvky.Okno( vlastnik, "Hrubovací náčrt" );
            TextBox t = DialogPrvky.Cislo( vychozi, true, 60 );
            var chk = new CheckBox
            {
                Content = "zarovnat na rastr hrubovny (20 bodů editoru)",
                IsChecked = posledniRastr,
                Margin = new Thickness( 0, 8, 0, 0 ),
                ToolTip = "Jako VFP: body náčrtu se posunou na rastr - malé rozdíly rozměrů se mohou slít"
            };
            double? vysledek = null;
            var obsah = new StackPanel { Margin = new Thickness( 15 ) };
            obsah.Children.Add( DialogPrvky.Radek( DialogPrvky.Popis( "Zadejte zvětšení:" ), t,
                                                   DialogPrvky.Popis( $"  (nejvýše {Kresleni.VykovekExport.ZvetseniMax.ToString( CultureInfo.CurrentCulture )})" ) ) );
            obsah.Children.Add( chk );
            obsah.Children.Add( DialogPrvky.Tlacitka( w, () =>
            {
                vysledek = Kresleni.VykovekExport.PlatneZvetseni( DialogPrvky.Hodnota( t ) );
                return true;
            }, "OK" ) );
            w.Content = obsah;
            w.Loaded += (s, e) => t.Focus();
            bool ok = w.ShowDialog() == true;
            if (ok)
                posledniRastr = chk.IsChecked == true;
            rastr = posledniRastr;
            return ok ? vysledek : null;
        }
    }


    /// <summary> spolecne prvky dialogu vykovku </summary>
    static class DialogPrvky
    {
        public static readonly Brush Modra = new SolidColorBrush( Color.FromRgb( 0, 64, 255 ) );     // VFP forecolor 16744448 (ciste)
        public static readonly Brush Cervena = Brushes.Red;                                           // VFP 255 (kovane)

        public static Window Okno(Window vlastnik, string titulek)
        {
            var w = new Window
            {
                Title = titulek,
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = vlastnik != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false,
                Background = new SolidColorBrush( Color.FromRgb( 245, 244, 240 ) )
            };
            if (vlastnik != null && vlastnik.IsVisible)
                w.Owner = vlastnik;
            return w;
        }

        public static TextBox Cislo(double hodnota, bool desetinne = false, double sirka = 56, Brush barva = null)
        {
            var t = new TextBox
            {
                Width = sirka,
                Height = 22,
                Margin = new Thickness( 0, 2, 0, 2 ),
                HorizontalContentAlignment = HorizontalAlignment.Right,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontFamily = new FontFamily( "Courier New" ),
                FontWeight = FontWeights.Bold,
                Foreground = barva ?? Brushes.Black,
                Text = Format( hodnota, desetinne )
            };
            t.GotKeyboardFocus += (s, e) => t.SelectAll();
            return t;
        }

        public static string Format(double x, bool desetinne) => x == 0 ? "" : desetinne ? x.ToString( "0.0#", CultureInfo.CurrentCulture ) : Vfp.N( x ).ToString( CultureInfo.CurrentCulture );

        /// <summary> cislo z textboxu (prazdne / neplatne = 0, tecka i carka) </summary>
        public static double Hodnota(TextBox t)
        {
            string s = (t.Text ?? "").Trim().Replace( " ", "" );
            if (s.Length == 0)
                return 0;
            s = s.Replace( ",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator ).Replace( ".", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator );
            return double.TryParse( s, NumberStyles.Float, CultureInfo.CurrentCulture, out double d ) ? d : 0;
        }

        public static int HodnotaInt(TextBox t) => Vfp.N( Hodnota( t ) );

        public static TextBlock Popis(string text, double sirka = double.NaN, Brush barva = null) => new TextBlock
        {
            Text = text,
            Width = sirka,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness( 0, 0, 5, 0 ),
            Foreground = barva ?? Brushes.DimGray
        };

        public static ComboBox Combo(IEnumerable<Polozka> polozky, string kod, double sirka)
        {
            var c = new ComboBox
            {
                Width = sirka,
                Height = 22,
                Margin = new Thickness( 0, 2, 0, 2 ),
                DisplayMemberPath = nameof( Polozka.Text ),
                SelectedValuePath = nameof( Polozka.Kod ),
                ItemsSource = polozky.ToList()
            };
            c.SelectedValue = kod ?? "";
            return c;
        }

        public static StackPanel Tlacitka(Window w, Func<bool> ulozit, string textUlozit = "Uložit")
        {
            // bez IsDefault: Enter v poli nesmi hned ukladat (kontrola by hlasila jeste nevyplnena pole)
            var ok = new Button { Content = textUlozit, MinWidth = 80, Height = 26, Margin = new Thickness( 0, 0, 8, 0 ) };
            var zrusit = new Button { Content = "Zrušit", MinWidth = 80, Height = 26, IsCancel = true };
            void Uloz()
            {
                ok.Focus();     // dokonci editaci textboxu
                if (ulozit())
                    w.DialogResult = true;
            }
            ok.Click += (s, e) => Uloz();
            // Enter jako ve VFP: posun na dalsi pole, za poslednim polem ulozit
            w.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Return)
                    return;
                if (Keyboard.FocusedElement is Button || Keyboard.FocusedElement is ComboBoxItem
                    || (Keyboard.FocusedElement is ComboBox cb && cb.IsDropDownOpen))
                    return;
                if (!(Keyboard.FocusedElement is UIElement el))
                    return;
                e.Handled = true;
                el.MoveFocus( new TraversalRequest( FocusNavigationDirection.Next ) );
                if (Keyboard.FocusedElement is Button || ReferenceEquals( Keyboard.FocusedElement, el ))
                    Uloz();
            };
            return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness( 0, 10, 0, 0 ), Children = { ok, zrusit } };
        }

        public static StackPanel Radek(params UIElement[] prvky)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var x in prvky)
                p.Children.Add( x );
            return p;
        }
    }


    /// <summary>
    /// dialog modulu (VFP formular VME19_1): tvar modulu, ciste rozmery, pri oprave spocitaneho vykovku i kovane rozmery a tolerance
    /// </summary>
    class ModulOkno
    {
        readonly VykovekUtility.Vykovek v;
        readonly VykovekUtility.Vykovek.NavrhModulu n;
        readonly Window w;
        readonly ComboBox cboTvar;
        readonly Image obrazek;
        readonly TextBox tAc, tBc, tDc, tLc, tAk, tAtp, tAtm, tBk, tBtp, tBtm, tDk, tDtp, tDtm, tLk;
        readonly TextBlock pA, pB, pD, pL, pAk, pBk, pDk, pLk;
        readonly FrameworkElement radekB, radekD, hlavickaKov;
        readonly bool kovane;

        /// <summary> slozka obrazku modulu (VFP goa.cPathImg + "\vykovek\") </summary>
        static string CestaObrazku => ConfigurationManager.AppSettings[ "CestaObrazkuModulu" ] ?? "";

        public ModulOkno(Window vlastnik, VykovekUtility.Vykovek vykovek, VykovekUtility.Vykovek.NavrhModulu navrh)
        {
            v = vykovek;
            n = navrh;
            Modul m = n.Modul;
            kovane = n.Akce == AkceModulu.Opravit && v.Tmx.FIsVypocet.Length > 0;
            w = DialogPrvky.Okno( vlastnik, n.Akce == AkceModulu.Opravit ? "  oprava modulu" : "  vstup modulu" );

            obrazek = new Image { Width = 200, Height = 200, Stretch = Stretch.Uniform, Margin = new Thickness( 0, 0, 10, 0 ), VerticalAlignment = VerticalAlignment.Top };
            cboTvar = new ComboBox
            {
                Width = 200,
                Height = 22,
                DisplayMemberPath = nameof( VykovekUtility.Vykovek.TvarModulu.Fdd02 ),
                SelectedValuePath = nameof( VykovekUtility.Vykovek.TvarModulu.Fdd01 ),
                ItemsSource = v.NabidkaTvaru( n ),
                Foreground = DialogPrvky.Modra
            };
            cboTvar.SelectedValue = m.FDD01;
            cboTvar.SelectionChanged += (s, e) => ZmenaTvaru();

            Brush mo = DialogPrvky.Modra, cv = DialogPrvky.Cervena;
            tAc = DialogPrvky.Cislo( m.FAc, barva: mo );
            tBc = DialogPrvky.Cislo( m.FBc, barva: mo );
            tDc = DialogPrvky.Cislo( m.FDc, barva: mo );
            tLc = DialogPrvky.Cislo( m.FLc, barva: mo );
            tAk = DialogPrvky.Cislo( m.FAk, barva: cv );
            tAtp = DialogPrvky.Cislo( m.FAtp, sirka: 34, barva: cv );
            tAtm = DialogPrvky.Cislo( m.FAtm, sirka: 34, barva: cv );
            tBk = DialogPrvky.Cislo( m.FBk, barva: cv );
            tBtp = DialogPrvky.Cislo( m.FBtp, sirka: 34, barva: cv );
            tBtm = DialogPrvky.Cislo( m.FBtm, sirka: 34, barva: cv );
            tDk = DialogPrvky.Cislo( m.FDk, barva: cv );
            tDtp = DialogPrvky.Cislo( m.FDtp, sirka: 34, barva: cv );
            tDtm = DialogPrvky.Cislo( m.FDtm, sirka: 34, barva: cv );
            tLk = DialogPrvky.Cislo( m.FLk, barva: cv );
            pA = DialogPrvky.Popis( "", 40 );
            pB = DialogPrvky.Popis( "", 40 );
            pD = DialogPrvky.Popis( "d :", 40 );
            pL = DialogPrvky.Popis( "", 40 );
            pAk = DialogPrvky.Popis( "", 40 );
            pBk = DialogPrvky.Popis( "", 40 );
            pDk = DialogPrvky.Popis( "d :", 40 );
            pLk = DialogPrvky.Popis( "", 40 );

            FrameworkElement Kov(TextBlock p, TextBox k, TextBox tp, TextBox tm)
            {
                var r = DialogPrvky.Radek( p, k );
                if (tp != null)
                {
                    r.Children.Add( new TextBlock { Text = " +", VerticalAlignment = VerticalAlignment.Center } );
                    r.Children.Add( tp );
                    r.Children.Add( new TextBlock { Text = " −", VerticalAlignment = VerticalAlignment.Center } );
                    r.Children.Add( tm );
                }
                r.Visibility = kovane ? Visibility.Visible : Visibility.Collapsed;
                r.Margin = new Thickness( 20, 0, 0, 0 );
                return r;
            }
            StackPanel Radek(TextBlock p, TextBox c, FrameworkElement kov) => DialogPrvky.Radek( p, c, kov );

            hlavickaKov = new TextBlock { Text = "kované", Foreground = cv, Margin = new Thickness( 80, 0, 0, 0 ), Visibility = kovane ? Visibility.Visible : Visibility.Collapsed };
            var hlavicka = DialogPrvky.Radek( new TextBlock { Text = "čisté", Foreground = mo, Margin = new Thickness( 45, 6, 0, 2 ) }, hlavickaKov );
            var radekA = Radek( pA, tAc, Kov( pAk, tAk, tAtp, tAtm ) );
            radekB = Radek( pB, tBc, Kov( pBk, tBk, tBtp, tBtm ) );
            radekD = Radek( pD, tDc, Kov( pDk, tDk, tDtp, tDtm ) );
            var radekL = Radek( pL, tLc, Kov( pLk, tLk, null, null ) );

            var prave = new StackPanel
            {
                Children =
                {
                    DialogPrvky.Radek( DialogPrvky.Popis( "modul :", 50 ), cboTvar ),
                    hlavicka, radekA, radekB, radekD, radekL
                }
            };
            var obsah = new StackPanel { Margin = new Thickness( 10 ) };
            obsah.Children.Add( DialogPrvky.Radek( obrazek, prave ) );
            obsah.Children.Add( DialogPrvky.Tlacitka( w, Ulozit ) );
            w.Content = obsah;
            w.Loaded += (s, e) => (m.FDD01.Length == 0 ? (Control)cboTvar : tAc).Focus();
            Popisky();
        }

        public bool Zobraz() => w.ShowDialog() == true;

        string TvarVybrany => cboTvar.SelectedValue as string ?? "";

        /// <summary> VFP VME19_VALID_TVAR: delkovy pridavek a obrazek z DDD, kuzel prebira vetsi prumer souseda </summary>
        void ZmenaTvaru()
        {
            Modul m = n.Modul;
            m.FDD01 = TvarVybrany;
            var t = VykovekUtility.Vykovek.TvarDDD( m.FDD01 );
            string fdd08 = t?.Fdd08 ?? "";
            if (fdd08.Length > 1 && fdd08.Substring( 1, 1 ).Trim().Length > 0)
                m.FTollX = fdd08.Substring( 1, 1 );
            if (DialogPrvky.HodnotaInt( tAc ) == 0)
            {
                // vetsi prumer kuzele: > z predchoziho modulu, < z nasledujiciho (VFP SKIP -1 / 1 v tmv)
                int i = n.Puvodni != null ? v.Moduly.IndexOf( n.Puvodni ) : n.Index;
                Modul soused = null;
                if ("CPQ".Contains( m.FDD01 ) && m.FDD01.Length > 0)
                    soused = i - 1 >= 0 && i - 1 < v.Moduly.Count ? v.Moduly[ i - 1 ] : null;
                else if (m.FDD01 == "R")
                {
                    int j = n.Puvodni != null ? i + 1 : i;     // novy modul jeste neni v seznamu - nasledujici je na pozici vlozeni
                    soused = j >= 0 && j < v.Moduly.Count ? v.Moduly[ j ] : null;
                }
                int fac = soused != null && !soused.FNakovek ? soused.FAc : 0;
                tAc.Text = DialogPrvky.Format( fac, false );
            }
            Popisky();
        }

        /// <summary> popisky a viditelnost radku podle tvaru (VFP VME19_1 fvisible) </summary>
        void Popisky()
        {
            string t = TvarVybrany;
            bool Je(string s) => t.Length > 0 && s.Contains( t );
            string a = t == "B" ? "A :" : Je( "CPQR" ) ? "D1 :" : "D :";
            string b = t == "B" ? "B :" : "D2 :";
            string l = v.Tmx.FOsa == "S" ? "H :" : "L :";
            pA.Text = pAk.Text = a;
            pB.Text = pBk.Text = b;
            pL.Text = pLk.Text = l;
            radekB.Visibility = Je( "BCPQR" ) ? Visibility.Visible : Visibility.Collapsed;
            radekD.Visibility = Je( "DGHILMOPQR" ) ? Visibility.Visible : Visibility.Collapsed;
            tAc.IsEnabled = tLc.IsEnabled = t.Length > 0;
            var tv = VykovekUtility.Vykovek.TvarDDD( t );
            obrazek.Source = null;
            if (tv != null && tv.Fdd09.Length > 0)
            {
                string soubor = Path.Combine( CestaObrazku, tv.Fdd09 + ".bmp" );
                try
                {
                    if (File.Exists( soubor ))
                    {
                        var bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.UriSource = new Uri( soubor );
                        bi.EndInit();
                        obrazek.Source = bi;
                    }
                }
                catch { /* obrazek je jen napoveda */ }
            }
        }

        bool Ulozit()
        {
            Modul m = n.Modul;
            m.FDD01 = TvarVybrany;
            if (m.FDD01.Length == 0)
            {
                v.Zprava( "Není zadán modul." );
                return false;
            }
            bool b = radekB.Visibility == Visibility.Visible, d = radekD.Visibility == Visibility.Visible;
            m.FAc = DialogPrvky.HodnotaInt( tAc );
            m.FBc = b ? DialogPrvky.HodnotaInt( tBc ) : 0;     // VFP: neviditelne pole = 0
            m.FDc = d ? DialogPrvky.HodnotaInt( tDc ) : m.FDc;
            m.FLc = DialogPrvky.HodnotaInt( tLc );
            if (kovane)
            {
                m.FAk = DialogPrvky.HodnotaInt( tAk );
                m.FAtp = DialogPrvky.Hodnota( tAtp );
                m.FAtm = DialogPrvky.Hodnota( tAtm );
                m.FBk = b ? DialogPrvky.HodnotaInt( tBk ) : 0;
                m.FBtp = b ? DialogPrvky.Hodnota( tBtp ) : 0;
                m.FBtm = b ? DialogPrvky.Hodnota( tBtm ) : 0;
                if (d)
                {
                    m.FDk = DialogPrvky.HodnotaInt( tDk );
                    m.FDtp = DialogPrvky.Hodnota( tDtp );
                    m.FDtm = DialogPrvky.Hodnota( tDtm );
                }
                m.FLk = DialogPrvky.HodnotaInt( tLk );
            }
            return v.PotvrdModul( n );
        }
    }


    /// <summary> dialog nakovku (VFP formular VME19_2) </summary>
    class NakovekOkno
    {
        readonly VykovekUtility.Vykovek v;
        readonly VykovekUtility.Vykovek.NavrhModulu n;
        readonly Window w;
        readonly ComboBox cboTyp, cboRucne, cboJedn;
        readonly TextBox t2706, t2707, t2705, t2703;

        public NakovekOkno(Window vlastnik, VykovekUtility.Vykovek vykovek, VykovekUtility.Vykovek.NavrhModulu navrh)
        {
            v = vykovek;
            n = navrh;
            Modul m = n.Modul;
            w = DialogPrvky.Okno( vlastnik, "  vstup nákovku" );
            Brush mo = DialogPrvky.Modra;
            cboTyp = DialogPrvky.Combo( v.NakovkyTypy( filtr: true ), m.F2702, 150 );
            cboRucne = DialogPrvky.Combo( VykovekUtility.Vykovek.NakovkyVypocet(), m.FNRucne, 70 );
            cboJedn = DialogPrvky.Combo( VykovekUtility.Vykovek.NakovkyJednotky(), m.F2704, 150 );
            t2706 = DialogPrvky.Cislo( m.F2706, barva: mo );
            t2707 = DialogPrvky.Cislo( m.F2707, barva: mo );
            t2705 = DialogPrvky.Cislo( m.F2705, barva: mo );
            t2703 = DialogPrvky.Cislo( m.F2703, sirka: 40, barva: mo );
            cboTyp.SelectionChanged += (s, e) => Povoleni();
            cboRucne.SelectionChanged += (s, e) => Povoleni();
            cboJedn.SelectionChanged += (s, e) =>
            {
                if (DialogPrvky.HodnotaInt( t2703 ) == 0)
                    t2703.Text = (cboJedn.SelectedValue as string) == "%" ? "100" : "1";
                Povoleni();
            };
            const double sp = 95;
            var obsah = new StackPanel
            {
                Margin = new Thickness( 10 ),
                Children =
                {
                    DialogPrvky.Radek( DialogPrvky.Popis( "modul :", sp ), new TextBlock { Text = m.FTextMod, Foreground = mo, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center } ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "typ nákovku :", sp ), cboTyp ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "D nebo A :", sp ), t2706, new Border { Width = 8 }, cboRucne ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "H nebo B :", sp ), t2707 ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "délka L :", sp ), t2705 ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "typ množství :", sp ), cboJedn ),
                    DialogPrvky.Radek( DialogPrvky.Popis( "počet :", sp ), t2703 )
                }
            };
            obsah.Children.Add( DialogPrvky.Tlacitka( w, Ulozit ) );
            w.Content = obsah;
            w.Loaded += (s, e) => cboTyp.Focus();
            Povoleni();
        }

        public bool Zobraz() => w.ShowDialog() == true;

        /// <summary> VFP VME19_2 fvisible (prazdny typ je v kazde mnozine - '$') </summary>
        void Povoleni()
        {
            string typ = cboTyp.SelectedValue as string ?? "", rucne = cboRucne.SelectedValue as string ?? "", jedn = cboJedn.SelectedValue as string ?? "";
            bool Je(string s) => typ.Length == 0 || s.Contains( typ );
            t2706.IsEnabled = Je( "NTMKZz" ) && rucne == "R";
            t2707.IsEnabled = v.Tmx.FDF01 == "90" || (typ.Length > 0 && "MKz".Contains( typ )) || (typ == "N" && (n.Modul.FDD01 == "B" || rucne == "R"));
            t2705.IsEnabled = !Je( "O " );
            cboJedn.IsEnabled = typ.Length > 0;
            t2703.IsEnabled = typ.Length > 0 && jedn.Length > 0;
        }

        bool Ulozit()
        {
            Modul m = n.Modul;
            m.F2702 = cboTyp.SelectedValue as string ?? "";
            m.FNRucne = cboRucne.SelectedValue as string ?? "";
            m.F2704 = cboJedn.SelectedValue as string ?? "";
            m.F2706 = DialogPrvky.HodnotaInt( t2706 );
            m.F2707 = DialogPrvky.HodnotaInt( t2707 );
            m.F2705 = DialogPrvky.HodnotaInt( t2705 );
            m.F2703 = DialogPrvky.HodnotaInt( t2703 );
            return v.PotvrdNakovek( n );
        }
    }


    /// <summary> editace jedne bunky mrizky modulu (VFP VME19_X_GET_WHEN / POST) - male okno u bunky </summary>
    static class EditorBunky
    {
        /// <summary> cisla (1 = rozmer, 3 = rozmer + tolerance); null = zruseno </summary>
        public static double[] Cisla(Window vlastnik, Point kde, string titulek, double[] hodnoty, bool desetinne = false)
        {
            Window w = DialogPrvky.Okno( vlastnik, titulek );
            Umisti( w, kde );
            var pole = new List<TextBox>();
            var radek = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < hodnoty.Length; i++)
            {
                if (i == 1)
                    radek.Children.Add( new TextBlock { Text = " +", VerticalAlignment = VerticalAlignment.Center } );
                if (i == 2)
                    radek.Children.Add( new TextBlock { Text = " −", VerticalAlignment = VerticalAlignment.Center } );
                var t = DialogPrvky.Cislo( hodnoty[ i ], desetinne || i > 0, i == 0 ? 60 : 40 );
                pole.Add( t );
                radek.Children.Add( t );
            }
            double[] vysledek = null;
            var obsah = new StackPanel { Margin = new Thickness( 10 ), Children = { radek } };
            obsah.Children.Add( DialogPrvky.Tlacitka( w, () =>
            {
                vysledek = pole.Select( DialogPrvky.Hodnota ).ToArray();
                return true;
            }, "OK" ) );
            w.Content = obsah;
            w.Loaded += (s, e) => pole[ 0 ].Focus();
            return w.ShowDialog() == true ? vysledek : null;
        }

        /// <summary> vyber z ciselniku; null = zruseno </summary>
        public static string Volba(Window vlastnik, Point kde, string titulek, List<Polozka> polozky, string kod)
        {
            Window w = DialogPrvky.Okno( vlastnik, titulek );
            Umisti( w, kde );
            var c = DialogPrvky.Combo( polozky, kod, 130 );
            string vysledek = null;
            var obsah = new StackPanel { Margin = new Thickness( 10 ), Children = { c } };
            obsah.Children.Add( DialogPrvky.Tlacitka( w, () =>
            {
                vysledek = c.SelectedValue as string ?? "";
                return true;
            }, "OK" ) );
            w.Content = obsah;
            w.Loaded += (s, e) => c.Focus();
            return w.ShowDialog() == true ? vysledek : null;
        }

        static void Umisti(Window w, Point kde)
        {
            if (double.IsNaN( kde.X ))
                return;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = kde.X;
            w.Top = kde.Y;
        }
    }
}
