# Fastpad

<<<<<<< HEAD
Clone do Bloco de Notas do Windows 10, recriado do zero com interface moderna e suporte a tema escuro.

## Funcionalidades

- Edição de texto com codificação configurável
- Localizar, Substituir, Ir Para Linha
- Configurar Página com pré-visualização ao vivo (tamanho do papel, orientação, margens)
- Impressão e pré-visualização de impressão
- Cabeçalho/rodapé com tokens (&f, &p, &d, &t)
- Tema claro/escuro com persistência
- Interface multilíngue (localização via JSON)

## Tecnologia

- **Linguagem:** C# 13
- **Framework:** .NET 10
- **UI:** WPF (Windows Presentation Foundation)
- **IDE:** Visual Studio 2022 / OpenCode CLI

## Autor

Desenvolvido por Romulo Rocha com assistência do OpenCode (Claude Opus 4.6).

## Como executar

```bash
dotnet run --project Fastpad
```
=======
Fastpad is a modern text editor built with WPF and .NET 10, designed for simplicity, customization, and productivity.

## Features
- Full-featured text editing (open/save, undo/redo, cut/copy/paste, advanced find/replace)
- Customizable themes (light/dark) with personal theme creation via ThemeManager.cs
- Multilingual support (English default, structured for easy addition of new languages via LocalizationManager.cs)
- Quick presets for margins (MarginPreset.cs) and paper sizes (PaperPreset.cs) for printing/layout
- Custom application icon (icons\icon.ico)

## Improvements
- Performance optimized for large files (>100 MB)
- Fixed memory leaks identified in beta versions
- Enhanced accessibility (keyboard navigation, visual contrast)

## System Requirements
- Windows 10/11 (64-bit)
- .NET 10.0 Runtime (included in installer or available separately)

## Installation
1. Download `Fastpad-v1.0.0.zip` from the "Assets" section of this release.
2. Extract the contents to a folder of your choice.
3. Run `Fastpad.exe` to start the application.

## Known Issues
- No critical issues reported in this stable release.

## Feedback and Contributions
Report issues or suggest new features via the [GitHub Issues](https://github.com/seuusuario/fastpad/issues).
*This project is licensed under the MIT License - see the LICENSE.md file for details.*

---

# Fastpad

Fastpad é um editor de texto moderno criado com WPF e .NET 10, projetado para simplicidade, personalização e produtividade.

## Funcionalidades
- Edição completa de texto (abrir/salvar, desfazer/refazer, recortar/copiar/colar, busca/substituição avançada)
- Temas personalizáveis (claro/escuro) com criação de temas pessoais via ThemeManager.cs
- Suporte multilíngue (inglês padrão, estruturado para fácil adição de novos idiomas via LocalizationManager.cs)
- Predefinições rápidas para margens (MarginPreset.cs) e tamanhos de papel (PaperPreset.cs) para impressão/layout
- Ícone personalizado da aplicação (icons\icon.ico)

## Melhorias
- Desempenho otimizado para arquivos grandes (>100 MB)
- Correção de vazamentos de memória identificados nas versões beta
- Acessibilidade aprimorada (navegação por teclado, contraste visual)

## Requisitos do Sistema
- Windows 10/11 (64-bit)
- .NET 10.0 Runtime (incluído no instalador ou disponível separadamente)

## Instalação
1. Baixe o arquivo `Fastpad-v1.0.0.zip` na seção "Assets" desta release.
2. Extraia o conteúdo em uma pasta de sua escolha.
3. Execute `Fastpad.exe` para iniciar o aplicativo.

## Problemas Conhecidos
- Nenhum problema crítico relatado nesta versão estável.

## Feedback e Contribuições
Relate problemas ou sugira novas funcionalidades através das [Issues do GitHub](https://github.com/seuusuario/fastpad/issues).
*Este projeto está licenciado sob a Licença MIT - veja o arquivo LICENSE.md para detalhes.*

MIT License

Copyright (c) 2026 Romulo Rocha Santos

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
>>>>>>> ddd3392c9760d0a9d7eff60bc84b5b52c79f3bf9
