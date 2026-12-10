# Third-Party Notices

`nextxch-litewebmail` is licensed under the **GNU Affero General Public License v3.0 (AGPL-3.0-only)**. See [LICENSE](LICENSE).

This project uses and redistributes the following open-source third-party components, all of which are licensed under permissive licenses compatible with AGPLv3.

---

## Bundled & Runtime Dependencies

| Component | Version | License | Copyright / Author | Project URL |
| :--- | :--- | :--- | :--- | :--- |
| **MailKit** | 5.1.0 | MIT | Copyright (c) 2013-2026 .NET Foundation and Contributors (Jeffrey Stedfast) | https://github.com/jstedfast/MailKit |
| **MimeKit.Core** | 5.1.0 | MIT | Copyright (c) 2013-2026 .NET Foundation and Contributors (Jeffrey Stedfast) | https://github.com/jstedfast/MimeKit |
| **HtmlSanitizer** | 11.0.88 | MIT | Copyright (c) 2013-2026 Michael Ganss | https://github.com/mganss/HtmlSanitizer |
| **AngleSharp** | 1.11.1 | MIT | Copyright (c) 2013-2026 AngleSharp | https://anglesharp.github.io/ |
| **AngleSharp.Css** | 1.6.0 | MIT | Copyright (c) AngleSharp.Css Contributors | https://anglesharp.github.io/ |
| **@microsoft/signalr** | 8.0.7 | MIT | Copyright (c) .NET Foundation and Contributors | https://github.com/dotnet/aspnetcore |

`wwwroot/vendor/signalr.min.js` is the prebuilt browser bundle of `@microsoft/signalr` 8.0.7 (see also `wwwroot/vendor/signalr.LICENSE.txt`).

---

## Container Runtime Components (Docker Image Only)

When distributed as a container image built from the included `Dockerfile`, the image additionally includes:

- **.NET 11 ASP.NET Core Runtime** (`mcr.microsoft.com/dotnet/aspnet:11.0-alpine`) - MIT License, Copyright (c) .NET Foundation and Contributors (https://github.com/dotnet/aspnetcore)
- **Alpine Linux base packages** (`musl`, `busybox`, etc.) - MIT / GPL-2.0 / respective Alpine package licenses (https://alpinelinux.org/)
- **ICU (`icu-libs`)** - Unicode-3.0 License (https://unicode.org/license.txt)
- **IANA Time Zone Database (`tzdata`)** - Public Domain (https://www.iana.org/time-zones)

---

## Development & Test-Only Dependencies (Not Redistributed at Runtime)

- **xUnit.net v3 (`xunit.v3`, `xunit.runner.visualstudio`)** - Apache-2.0 License, Copyright (c) .NET Foundation (https://xunit.net/)
- **Microsoft.NET.Test.Sdk / Microsoft.Testing.Platform** - MIT License, Copyright (c) Microsoft Corporation (https://github.com/microsoft/vstest)

---

## License Texts

### MIT License

Applies to: **MailKit**, **MimeKit.Core**, **HtmlSanitizer**, **AngleSharp**, **AngleSharp.Css**, **@microsoft/signalr**, **.NET / ASP.NET Core Runtime**, and **Microsoft.NET.Test.Sdk**.

```text
MIT License

Copyright (c) respective copyright holders listed above.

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
```
