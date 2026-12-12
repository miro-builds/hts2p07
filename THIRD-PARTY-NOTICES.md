# Third-party notices

`hts2p07.exe` is a self-contained .NET application: the files below are built into it.

| Component | Version | Licence | Source |
|---|---|---|---|
| .NET runtime and WPF | 10.0 | MIT | https://github.com/dotnet/runtime, https://github.com/dotnet/wpf |
| MaterialDesignThemes | 5.1.0 | MIT | https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit |
| MaterialDesignColors | 3.1.0 | MIT | https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit |
| Microsoft.Xaml.Behaviors.Wpf | 1.1.39 | MIT | https://github.com/microsoft/XamlBehaviorsWpf |
| Roboto font (shipped with MaterialDesignThemes) | | Apache 2.0 | https://github.com/googlefonts/roboto |

The .NET runtime carries its own third-party notices:
https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT

## MIT licence

Copyright (c) James Willock, Mulholland Software and Contributors (MaterialDesignThemes, MaterialDesignColors);
Copyright (c) Microsoft Corporation (.NET, WPF, Microsoft.Xaml.Behaviors.Wpf).

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
documentation files (the "Software"), to deal in the Software without restriction, including without limitation the
rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit
persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the
Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Apache licence 2.0 (Roboto)

The Roboto font is licensed under the Apache License, Version 2.0: https://www.apache.org/licenses/LICENSE-2.0

## Used by the tests only

`dasm662` (asm662 package, win32 v1.2), by Andy Sloane, BSD licence, from the PGMFI project on SourceForge. The
optional test `Every_output_disassembles_as_intended` runs it to disassemble each converted image. It is neither in
this repository nor in `hts2p07.exe`.
