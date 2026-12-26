using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace PRDTech.Diagnostico
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Modo CLI opcional (--export "C:\pasta" [--private]) para testes automatizados / bancada
            if (args != null && args.Length >= 2 && string.Equals(args[0], "--export", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string outDir = args[1];
                    bool priv = args.Any(a => string.Equals(a, "--private", StringComparison.OrdinalIgnoreCase));
                    Directory.CreateDirectory(outDir);
                    DiagnosticReport r = Collectors.RunAll(null);
                    string pcLabel = priv ? "Anonimo" : r.ComputerName;
                    string zipPath = Path.Combine(outDir, string.Format("PRD_Tech_Diagnostico_{0}_{1}.zip", pcLabel, r.CollectedAt.ToString("yyyyMMdd_HHmm")));
                    ReportExporter.ExportZipPackage(r, zipPath, priv);
                    File.WriteAllText(Path.Combine(outDir, "Relatorio_Visual_PRD_Tech.html"), ReportExporter.BuildHtml(r, priv), System.Text.Encoding.UTF8);
                    ReportExporter.ExportMarkdownFile(r, Path.Combine(outDir, "relatorio_diagnostico.md"), priv);
                    return 0;
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(Path.Combine(args[1], "erro_cli.txt"), ex.ToString()); } catch { }
                    return 1;
                }
            }

            try
            {
                Application app = new Application();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    MessageBox.Show("Erro inesperado:\n" + e.Exception.Message, "PRD Tech Diagnóstico", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                MainWindow win = new MainWindow();
                app.Run(win);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não foi possível iniciar o PRD Tech Diagnóstico:\n" + ex.Message, "PRD Tech", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
