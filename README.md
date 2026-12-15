# PRD Tech Diagnóstico (`PRDTechDiagnostico.exe` · v0.1.0)

> **Ferramenta gratuita, leve (~170 KB), 100% somente leitura e de código aberto para diagnóstico rápido de PCs Windows (hardware, bateria de notebook, saúde de discos, logs de Telas Azuis, antivírus/Windows Update, memória, boot e jogos) — sem IA, sem instalação e sem alterar nada no sistema.**

Desenvolvida pela **[PRD Tech](https://instagram.com/prd.tech)** (`TECNOLOGIA • MANUTENÇÃO • SUPORTE`) para pré-diagnóstico remoto de clientes, uso em bancada e contribuição livre para a comunidade.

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

## 🛠️ Como Compilar do Zero (Zero Dependências Externas)

Não exige Visual Studio nem instalação de SDK extra — usa o compilador `.NET Framework 4.8` nativo do Windows 10/11:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

O executável final será gerado em `dist\PRDTechDiagnostico.exe`.

---

## 🔒 Privacidade, Segurança e Como Auditar
* **Zero telemetria:** nenhum dado é enviado automaticamente para a internet — funciona 100% offline.
* **100% local e somente leitura:** o relatório só sai do PC se o próprio usuário exportar o `.ZIP`/HTML e enviar manualmente.
* **Build transparente via GitHub Actions:** os executáveis oficiais da aba **Releases** são compilados automaticamente pelos servidores do GitHub diretamente a partir do código aberto em `src/` (confira o workflow em `.github/workflows/release.yml`).
* **Verificação por SHA-256:** toda Release acompanha o arquivo `SHA256SUMS.txt` para confirmar que o executável baixado é idêntico ao compilado pelo GitHub (`Get-FileHash .\PRDTechDiagnostico.exe -Algorithm SHA256`).
* **Código aberto (MIT):** qualquer pessoa pode auditar `src/Collectors.cs`, ler nossa [Política de Segurança](SECURITY.md) e compilar o `.exe` localmente com `.\build.ps1`.

---

**PRD Tech** — *Tecnologia sem complicação.*  
Instagram: [@prd.tech](https://instagram.com/prd.tech)
