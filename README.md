# PRD Tech Diagnóstico (`PRDTechDiagnostico.exe` · v0.1.0)

> **Ferramenta gratuita, leve (~170 KB), 100% somente leitura e de código aberto para diagnóstico rápido de PCs Windows (hardware, bateria de notebook, saúde de discos, logs de Telas Azuis, antivírus/Windows Update, memória, boot e jogos) — Sem instalação e sem alterar nada no sistema.**

Desenvolvida pela **[PRD Tech](https://instagram.com/prd.tech)** para pré-diagnóstico remoto de clientes, uso em bancada e contribuição livre para a comunidade.

---

## ✨ O que a ferramenta faz

1. **100% Somente Leitura:** nunca altera registro, serviços, programas ou arquivos pessoais (nem toca na pasta `Downloads`).
2. **Interface Visual Simples com Semáforo (🟢 OK · 🟡 Atenção · 🔴 Crítico):**
   * **Nota de Saúde & Desempenho (0–100)** calculada localmente por regras determinísticas (zero dependência de IA ou internet).
   * **6 Cards de Resumo:** Hardware & Drivers, Armazenamento, Memória & Processos, Saúde, Logs & Seg., Boot & Sistema, Jogos & Fluidez.
   * **Pontos Encontrados em Linguagem Didática:** explica o que foi encontrado e o que pode ser melhorado.
3. **Coleta Completa de Dados & Logs:**
   * **Hardware & Bateria:** CPU, placa-mãe/BIOS, RAM (pentes, Dual/Single Channel, MHz, uso atual), GPU (modelo, versão/idade do driver, resolução/Hz, temperatura/VRAM NVIDIA via `nvidia-smi`) e **saúde da bateria em notebooks** (capacidade de fábrica × carga atual em % e ciclos).
   * **Armazenamento:** discos físicos (SSD NVMe/SATA vs HD mecânico), saúde SMART (temperatura, desgaste, horas ligado quando em modo Admin), espaço livre e medição de temporários.
   * **Saúde, Logs & Segurança (últimos 30 dias):** Telas Azuis (BSOD/Minidump), erros `WHEA-Logger`, desligamentos inesperados (`Kernel-Power 41` / `6008`), resets de vídeo (`nvlddmkm`/`amdkmdag`), erros de disco/NTFS, dispositivos com erro no Gerenciador de Dispositivos, **status do Antivírus ativo** e **data do último Windows Update**.
   * **Desempenho & Jogos:** Top processos por RAM, programas ativos na inicialização (`StartupApproved`), plano de energia, Modo de Jogo, GameDVR, HAGS, Edge em 2º plano, Sensor de Armazenamento e detector de overlays/hooks (DisplayFusion, TaskBarHero, Afterburner, RGB).
4. **Modo Privacidade & Exportação em 1 Clique:**
   * **Modo Privacidade (ativado por padrão):** mascara automaticamente o nome do computador (`PC-ANONIMO`) e o nome de usuário do Windows (`Usuario` / `C:\Users\<Usuario>`) nos relatórios exportados (HTML, TXT, JSON e nome do arquivo `.ZIP`) — ideal para compartilhar em grupos, fóruns ou suporte.
   * **Relatório Visual HTML (`Relatorio_Visual_PRD_Tech.html`):** abre no navegador com visual escuro PRD Tech e botão de impressão/PDF.
   * **Pacote `.ZIP` completo (`PRD_Tech_Diagnostico_<PC>_<DATA>.zip`):** junta o HTML + `relatorio_tecnico_completo.txt` + `diagnostico_estruturado.json` pronto para salvar ou enviar para análise técnica.
   * **Copiar Resumo Rápido:** copia um resumo limpo de ~10 linhas (sem expor seu nome de usuário do Windows) para colar em qualquer chat ou fórum.

---

## 🚀 Como Usar (Usuário Final)

1. Baixe `PRDTechDiagnostico.exe` na pasta `dist/` (ou em *Releases* no GitHub).
2. Dê **duplo clique** no arquivo (não precisa instalar nada — funciona nativamente no Windows 10 e Windows 11).
   * *Nota sobre o Windows SmartScreen:* por ser um executável independente sem certificado digital pago, o Windows pode exibir *"O Windows protegeu o computador"* na primeira execução. Basta clicar em **Mais informações → Executar assim mesmo**. Todo o código-fonte está aberto neste repositório para auditoria.
3. Clique em **Iniciar Diagnóstico Completo** e aguarde ~10 segundos.
   * *(Opcional)* Para leitura completa de sensores SMART e logs restritos do Event Viewer, clique em **Reabrir como Admin** no canto superior direito.
4. Clique em **Abrir Relatório Visual (HTML)**, **Copiar Resumo** ou **Exportar Pacote (.ZIP)**.

### Modo Linha de Comando (Bancada / Automação)
```powershell
# Exportação padrão (bancada)
.\PRDTechDiagnostico.exe --export "C:\Temp\RelatorioCliente"

# Exportação com Modo Privacidade ativado (anonimizado)
.\PRDTechDiagnostico.exe --export "C:\Temp\RelatorioAnonimo" --private
```

---

## 🛠️ Como Compilar e Contribuir

### Opção 1 — Zero Dependências (Compilador nativo do Windows)
Não exige Visual Studio nem instalação de SDK extra — usa o `.NET Framework 4.8` nativo do Windows 10/11:

```powershell
# Compilar o executável em dist\PRDTechDiagnostico.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# Rodar a suíte de testes unitários (Analyzer + Modo Privacidade)
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
```

### Opção 2 — Visual Studio / VS Code (com IntelliSense e Debug)
Abra o arquivo `PRDTechDiagnostico.csproj` no Visual Studio ou VS Code (C# Dev Kit), ou rode `dotnet build`.
> *Nota para contribuidores:* o projeto usa `<LangVersion>5</LangVersion>` para manter 100% de compatibilidade com a compilação leve via `csc.exe` (`build.ps1`). Todo PR passa automaticamente por validação de build (`build.ps1` + `dotnet build`), testes unitários e auditoria do Modo Privacidade no GitHub Actions.

### Estrutura do Código
* `src/Models.cs` — modelos de dados do diagnóstico.
* `src/Collectors/` — coletores somente leitura separados por domínio (`HardwareCollector`, `StorageCollector`, `SettingsAndProcessesCollector`, `HealthSecurityNetworkCollector`).
* `src/Analyzer.cs` — motor determinístico de regras e nota 0–100.
* `src/ReportExporter.cs` — geração de HTML, TXT, JSON, `.ZIP` e máscara do Modo Privacidade.
* `src/UiTheme.cs` e `src/MainWindow.cs` — interface WPF escura PRD Tech.
* `tests/UnitTests.cs` — testes unitários das regras e anonimização.

---

## 🔒 Privacidade, Segurança e Como Auditar
* **Zero telemetria:** nenhum dado é enviado automaticamente para a internet — funciona 100% offline.
* **100% local e somente leitura:** o relatório só sai do PC se o próprio usuário exportar o `.ZIP`/HTML e enviar manualmente.
* **Build transparente via GitHub Actions:** os executáveis oficiais da aba **Releases** são compilados automaticamente pelos servidores do GitHub diretamente a partir do código aberto em `src/` (confira o workflow em `.github/workflows/release.yml`).
* **Verificação por SHA-256:** toda Release acompanha o arquivo `SHA256SUMS.txt` para confirmar que o executável baixado é idêntico ao compilado pelo GitHub (`Get-FileHash .\PRDTechDiagnostico.exe -Algorithm SHA256`).
* **Código aberto (MIT):** qualquer pessoa pode auditar `src/Collectors/`, ler nossa [Política de Segurança](SECURITY.md) e compilar o `.exe` localmente com `.\build.ps1`.

---


Instagram: [@prd.tech](https://instagram.com/prd.tech)
