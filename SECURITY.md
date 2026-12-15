# Política de Segurança e Transparência — PRD Tech Diagnóstico

O **PRD Tech Diagnóstico (`PRDTechDiagnostico.exe`)** foi projetado com foco absoluto em **transparência, privacidade e operação 100% somente leitura**.

## Garantias Técnicas
1. **100% Somente Leitura:** o código em `src/Collectors.cs` apenas consulta APIs nativas do Windows (WMI, Registro somente leitura, Event Viewer, `powercfg /getactivescheme` e `nvidia-smi`). Nenhuma chave de registro, serviço, driver ou arquivo pessoal é alterado ou removido.
2. **Zero Telemetria:** o aplicativo não faz conexões de rede automáticas, não envia dados para servidores externos e funciona totalmente offline.
3. **Modo Privacidade (ativado por padrão):** ao exportar relatórios (HTML, TXT, JSON ou `.ZIP`), o nome do computador e o nome do usuário do Windows são automaticamente mascarados (`PC-ANONIMO` / `Usuario`).
4. **Build Transparente no GitHub Actions:** os executáveis oficiais disponibilizados em **Releases** são compilados diretamente pelos servidores Windows do GitHub a partir do código-fonte público em `src/`, acompanhados do hash `SHA256SUMS.txt`.

## Por que o Windows SmartScreen pode exibir um alerta?
O Windows SmartScreen exibe um aviso padrão para qualquer `.exe` novo que não possua um certificado de assinatura de código pago (EV Code Signing), o que é comum em ferramentas gratuitas e de código aberto.

## Como verificar a integridade do executável baixado
1. Baixe `PRDTechDiagnostico.exe` e `SHA256SUMS.txt` da aba **Releases** oficial deste repositório.
2. No PowerShell, confira se o hash SHA-256 bate exatamente com o arquivo `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\PRDTechDiagnostico.exe -Algorithm SHA256
   ```
3. Se preferir, você também pode auditar `src/` e compilar o executável localmente do zero com `.\build.ps1` (sem baixar binários prontos).

## Reportar uma vulnerabilidade ou problema de segurança
Caso encontre qualquer falha, bug de privacidade ou sugestão de melhoria de segurança, abra uma **Issue** neste repositório ou entre em contato pelo canal oficial [@prd.tech](https://instagram.com/prd.tech).
