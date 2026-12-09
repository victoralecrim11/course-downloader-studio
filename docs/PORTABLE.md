# Course Downloader Studio - Windows x64 portátil

## Baixar e executar
1. Abra https://github.com/victoralecrim11/course-downloader-studio/actions/workflows/course-studio-ci.yml
2. Selecione uma execução bem-sucedida da branch main.
3. Em Artifacts, baixe CourseDownloaderStudio-win-x64. O GitHub entrega um ZIP (login pode ser necessário).
4. Extraia todo o ZIP para uma pasta e execute CourseDownloaderStudio.exe. Mantenha os demais arquivos ao lado do executável.
5. Use apenas em dispositivos autorizados e para conteúdos cujo download seja permitido.

A publicação self-contained inclui o runtime .NET 10 para Windows x64, portanto não exige SDK nem instalação separada do runtime. Não é um instalador nem um EXE único: o pacote usa os arquivos auxiliares do WPF, N_m3u8DL-RE e FFmpeg. A preferência de tema continua em %LOCALAPPDATA%/CourseDownloaderStudio/theme.txt. O pacote não requer Python.

## Atualizações
Cada push na main gera um novo artefato depois de passar nos testes. Também é possível executar o workflow manualmente na main. Os artefatos têm retenção de 30 dias; baixe a versão correspondente ao commit desejado. BUILD-INFO.txt identifica o commit e SHA256SUMS.txt contém os hashes dos arquivos.

## Compilar localmente (somente se autorizado e com SDK disponível)
Na raiz:
```powershell
./scripts/publish-portable.ps1
```
A saída padrão é artifacts/CourseDownloaderStudio-win-x64. Use um diretório vazio ou informe -OutputDirectory. Não altere restrições de segurança do dispositivo para executar a aplicação. A publicação não implica autorização da empresa.
