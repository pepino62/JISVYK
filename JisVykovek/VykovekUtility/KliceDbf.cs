// Klice z citace DA0 (VFP _XGENKEY: FDA01, FDK02, FDL01, FDM01) - jako VFP z DBF tabulek (prevzato z JISNACRT NacrtUtility\KliceDbf.cs).
// SQL tabulka da0 neni aktualni (VFP pracuje s DBF); obsluha citacu se vyhledove prevede do SQL cela najednou.
// Adresar DBF podle SQL databaze: App.config appSettings "KliceDbf.<databaze>" (napr. KliceDbf.JISZAL = \\NAFS1\_N\JISZAL\DAT).
// Bez nastaveni jen lokalni databaze (server "." / localhost) - SQL da0; jinak chyba (stary SQL citac by daval obsazene klice).
using JisResources;
using JisResources.Sources;
using System;
using System.Configuration;
using System.Data.OleDb;
using System.Data.SqlClient;

namespace JISVYK.VykovekUtility
{
    public static class KliceDbf
    {
        static string adresar;      // null = jeste nezjisteno, "" = SQL (lokalni databaze)
        static string databaze;

        /// <summary> VFP xScript('_XGENKEY', klic) - dalsi klic citace DA0 </summary>
        public static string GenKey(string fkey)
        {
            string k;
            if (Adresar().Length == 0)
            {
                string v = Convert.ToString( SpravaDat.Scalar( "SELECT da0.fvalue FROM da0 WHERE da0.fkey = CAST(@k AS char(10))", new { k = fkey } ) ?? "" ).Trim();
                if (v.Length == 0)
                    throw new JisException( $"V DA0 nenalezen klíč {fkey}" );
                k = LibSys.NextKey( v );
                SpravaDat.ExecPocet( "UPDATE da0 SET fvalue = @n WHERE da0.fkey = CAST(@k AS char(10))", new { n = k, k = fkey } );
            }
            else
                k = Dalsi( "da0", "fvalue", "fkey == ?", fkey.PadRight( 10 ), $"DA0 {fkey}" );
            if (string.IsNullOrWhiteSpace( k ))
                throw new JisException( $"Nepodařilo se vygenerovat klíč (DA0 {fkey})." );
            return k.Trim();
        }

        /// <summary> nazev SQL databaze (napr. JIS, JISZAL) - klic nastaveni v App.config </summary>
        public static string Databaze
        {
            get
            {
                if (databaze == null)
                {
                    var sb = new SqlConnectionStringBuilder( Convert.ToString( SpravaDat.Scalar( "SELECT CONCAT('Data Source=', @@SERVERNAME, ';Initial Catalog=', DB_NAME())" ) ?? "" ) );
                    databaze = sb.InitialCatalog ?? "";
                    serverLokalni = JeLokalni( (sb.DataSource ?? "").Split( '\\' )[ 0 ] );
                }
                return databaze;
            }
        }
        static bool serverLokalni;

        /// <summary> lokalni testovaci databaze (server "." / localhost / tento pocitac) </summary>
        public static bool LokalniDatabaze { get { _ = Databaze; return serverLokalni; } }

        static bool JeLokalni(string server)
            => string.Equals( server, Environment.MachineName, StringComparison.OrdinalIgnoreCase ) || server == "." || string.Equals( server, "localhost", StringComparison.OrdinalIgnoreCase );

        // precte hodnotu citace a zapise nasledujici; zapis jen pokud se hodnota mezitim nezmenila (soubezne VFP / jiny uzivatel) - jinak znovu
        static string Dalsi(string tabulka, string pole, string kde, string p1, string popis)
        {
            using (var c = new OleDbConnection( $"Provider=VFPOLEDB.1;Data Source={Adresar()};Collating Sequence=MACHINE" ))
            {
                c.Open();
                for (int pokus = 0; pokus < 50; pokus++)
                {
                    string stara;
                    using (var cmd = new OleDbCommand( $"SELECT {pole} FROM {tabulka} WHERE {kde}", c ))
                    {
                        cmd.Parameters.AddWithValue( "p1", p1 );
                        stara = cmd.ExecuteScalar() as string;
                    }
                    if (string.IsNullOrWhiteSpace( stara ))
                        throw new JisException( $"Nenalezen nebo prázdný čítač klíče {popis} ({Adresar()})." );
                    string nova = LibSys.NextKey( stara.Trim() );
                    using (var cmd = new OleDbCommand( $"UPDATE {tabulka} SET {pole} = ? WHERE {kde} AND {pole} == ?", c ))
                    {
                        cmd.Parameters.AddWithValue( "n", nova );
                        cmd.Parameters.AddWithValue( "p1", p1 );
                        cmd.Parameters.AddWithValue( "s", stara );
                        try
                        {
                            if (cmd.ExecuteNonQuery() == 1)
                                return nova;
                        }
                        catch (OleDbException)
                        {
                            // zaznam / soubor zamceny (VFP xFileLock) - zkusit znovu
                        }
                    }
                    System.Threading.Thread.Sleep( 100 );
                }
            }
            throw new JisException( $"Čítač klíče {popis} je dočasně nepřístupný - data nelze nyní uložit." );
        }

        static string Adresar()
        {
            if (adresar != null)
                return adresar;
            string cesta = ConfigurationManager.AppSettings[ "KliceDbf." + Databaze ];
            if (!string.IsNullOrWhiteSpace( cesta ))
                return adresar = cesta.Trim().TrimEnd( '\\' );
            if (LokalniDatabaze)
                return adresar = "";        // lokalni testovaci databaze - SQL citace
            throw new JisException( $"Pro databázi {Databaze} není nastaven adresář DBF tabulek s klíči (App.config KliceDbf.{Databaze})." );
        }
    }
}
