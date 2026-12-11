# Evidências de licença complementares

Revisão do inventário Linux gerado pela PR #15 (33 registros, 13 sem texto local). As licenças abaixo complementam os arquivos fornecidos pelos pacotes NuGet. Não representam uma aprovação jurídica de todos os componentes.

| Pacotes / versão | Arquivo | Procedência |
| --- | --- | --- |
| Avalonia, Desktop, FreeDesktop, Native, Remote.Protocol, Skia, Themes.Fluent, Win32, X11 — 11.3.12 | Avalonia-11.3.12.txt | [licence.md no commit indicado pelos nuspecs](https://github.com/AvaloniaUI/Avalonia/blob/37fbd9655cc581ff5b1c6b1fb1be4e3118c889d0/licence.md) |
| Avalonia.Controls.DataGrid 11.3.12 | Avalonia.Controls.DataGrid-11.3.12.txt | [licence.md no commit indicado pelo nuspec](https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid/blob/6a64185d273b4bda776c6b28855483b36601377e/licence.md) |
| Avalonia.BuildServices 11.3.2 | Avalonia.BuildServices-11.3.2.txt | [LICENSE no commit indicado pelo nuspec](https://github.com/AvaloniaUI/Avalonia.BuildServices/blob/777f975b0a0cecf0311273711d56697212c558c0/LICENSE) |
| Tmds.DBus.Protocol 0.21.3 | Tmds.DBus.Protocol-0.21.3.txt | [COPYING no commit indicado pelo nuspec](https://github.com/tmds/Tmds.DBus/blob/8cb04f66c330b64244e996ff68f685f27f7381a0/COPYING) |
| MicroCom.Runtime 0.11.0 | MicroCom.Runtime-0.11.0.txt | [NuGet da versão](https://www.nuget.org/packages/MicroCom.Runtime/0.11.0) declara MIT e Copyright 2021 © Nikita Tsukanov, coincidentes com [LICENSE upstream](https://github.com/kekekeks/MicroCom/blob/master/LICENSE). O nuspec não indica commit; a tag exata não foi localizada. |

Os textos foram preservados integralmente. O inventário ainda pode indicar ausência de arquivo local no pacote NuGet: consulte este mapa para os avisos complementares, sem alterar artificialmente a evidência original. A coleção é conservadora e pode incluir dependências de build e outras arquiteturas; confirme o conjunto distribuído nos artefatos finais, inclusive avisos adicionais de componentes nativos.

## Pendências da publicação

- Conferir o inventário Windows da build final e quaisquer novas versões/avisos.
- AppImage: o runtime type2-runtime 20251108 é vinculado estaticamente e contém libfuse. Verificar fontes, scripts, patches, avisos de todas as bibliotecas incorporadas e possibilidade de recompilar/relinkar o runtime, conforme suas licenças. Referências: https://github.com/AppImage/type2-runtime/releases/tag/20251108 e https://github.com/AppImage/type2-runtime.
- Confirmar a configuração OAuth desktop apropriada para distribuição e revisar o rascunho antes de publicar.
- Os binários de motores antigos não são parte da nova árvore nem dos novos pacotes; o histórico Git anterior não foi reescrito.

## Escopo da primeira release candidata

Os pacotes Windows EXE/ZIP, Linux TAR.GZ/Arch/DEB e extensão são preparados sem os motores herdados. O AppImage continua em CI, mas fica excluído por padrão dos assets oficiais enquanto a revisão estática do runtime estiver pendente. O modo prepare_only gera um pacote de revisão no Actions, sem criar tag ou release; a criação de rascunho exige confirmação de licenças. Inventários e textos complementares não são certificação jurídica.

## Fontes e atribuições nativas

Consulte [NATIVE-SOURCES.md](NATIVE-SOURCES.md), com a procedência do libgifcodec, eleição MPL 1.1 para os arquivos cobertos, fontes exatas arquivadas e atribuição FreeType. O texto integral MPL está em MPL-1.1.txt. O inventário e o arquivo de fontes são incluídos nos avisos incorporados aos executáveis e nos pacotes. A revisão dos componentes restantes e do inventário final permanece necessária antes de configurar a aprovação.
