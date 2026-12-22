# Third-party notices

SentinelOps is built on open-source software. This file lists the direct dependencies and the third-party code copied into the repository. Transitive dependencies keep their own licenses; `package-lock.json` and the NuGet restore graph are authoritative.

No license has been chosen for SentinelOps itself yet.

## Code copied into this repository

- **shadcn/ui** — `src/components/ui/*` were generated with the shadcn/ui CLI (`components.json`) and then used as project source. MIT License, Copyright (c) 2023 shadcn. The full MIT text is reproduced at the end of this file.
- **Lucide** icons are consumed through the `lucide-react` package (ISC).
- **Inter** and **IBM Plex Mono** are loaded at runtime from Google Fonts (SIL Open Font License 1.1); the font files are not redistributed here.

## npm packages (direct)

| Package | Version | License | Use |
| --- | --- | --- | --- |
| @hookform/resolvers | 5.7.1 | MIT | runtime |
| @microsoft/signalr | 10.0.11 | MIT | runtime |
| @radix-ui/react-accordion | 1.2.20 | MIT | runtime |
| @radix-ui/react-alert-dialog | 1.1.23 | MIT | runtime |
| @radix-ui/react-aspect-ratio | 1.1.15 | MIT | runtime |
| @radix-ui/react-avatar | 1.2.6 | MIT | runtime |
| @radix-ui/react-checkbox | 1.3.11 | MIT | runtime |
| @radix-ui/react-collapsible | 1.1.20 | MIT | runtime |
| @radix-ui/react-context-menu | 2.3.7 | MIT | runtime |
| @radix-ui/react-dialog | 1.1.23 | MIT | runtime |
| @radix-ui/react-dropdown-menu | 2.1.24 | MIT | runtime |
| @radix-ui/react-hover-card | 1.1.23 | MIT | runtime |
| @radix-ui/react-label | 2.1.15 | MIT | runtime |
| @radix-ui/react-menubar | 1.1.24 | MIT | runtime |
| @radix-ui/react-navigation-menu | 1.2.22 | MIT | runtime |
| @radix-ui/react-popover | 1.1.23 | MIT | runtime |
| @radix-ui/react-progress | 1.1.16 | MIT | runtime |
| @radix-ui/react-radio-group | 1.4.7 | MIT | runtime |
| @radix-ui/react-scroll-area | 1.2.18 | MIT | runtime |
| @radix-ui/react-select | 2.3.7 | MIT | runtime |
| @radix-ui/react-separator | 1.1.15 | MIT | runtime |
| @radix-ui/react-slider | 1.4.7 | MIT | runtime |
| @radix-ui/react-slot | 1.3.3 | MIT | runtime |
| @radix-ui/react-switch | 1.3.7 | MIT | runtime |
| @radix-ui/react-tabs | 1.1.21 | MIT | runtime |
| @radix-ui/react-toggle | 1.1.18 | MIT | runtime |
| @radix-ui/react-toggle-group | 1.1.19 | MIT | runtime |
| @radix-ui/react-tooltip | 1.2.16 | MIT | runtime |
| @tailwindcss/vite | 4.3.3 | MIT | runtime |
| @tanstack/react-query | 5.108.9 | MIT | runtime |
| @tanstack/react-router | 1.171.0 | MIT | runtime |
| @tanstack/react-router-ssr-query | 1.167.3 | MIT | runtime |
| @tanstack/react-start | 1.170.1 | MIT | runtime |
| @tanstack/router-plugin | 1.170.1 | MIT | runtime |
| class-variance-authority | 0.7.1 | Apache-2.0 | runtime |
| clsx | 2.1.1 | MIT | runtime |
| cmdk | 1.1.1 | MIT | runtime |
| date-fns | 4.4.0 | MIT | runtime |
| embla-carousel-react | 8.6.0 | MIT | runtime |
| input-otp | 1.4.2 | MIT | runtime |
| lucide-react | 0.575.0 | ISC | runtime |
| react | 19.2.8 | MIT | runtime |
| react-day-picker | 9.14.0 | MIT | runtime |
| react-dom | 19.2.8 | MIT | runtime |
| react-hook-form | 7.85.0 | MIT | runtime |
| react-resizable-panels | 4.12.2 | MIT | runtime |
| recharts | 2.15.4 | MIT | runtime |
| sonner | 2.0.8 | MIT | runtime |
| tailwind-merge | 3.6.0 | MIT | runtime |
| tailwindcss | 4.3.3 | MIT | runtime |
| tw-animate-css | 1.4.0 | MIT | runtime |
| vaul | 1.1.2 | MIT | runtime |
| vite-tsconfig-paths | 6.1.1 | MIT | runtime |
| @eslint/js | 9.39.5 | MIT | dev |
| @lovable.dev/vite-tanstack-config | 2.32.1 | MIT | dev |
| @types/node | 22.20.1 | MIT | dev |
| @types/react | 19.2.18 | MIT | dev |
| @types/react-dom | 19.2.4 | MIT | dev |
| @vitejs/plugin-react | 5.2.0 | MIT | dev |
| eslint | 9.39.5 | MIT | dev |
| eslint-config-prettier | 10.1.8 | MIT | dev |
| eslint-plugin-prettier | 5.5.6 | MIT | dev |
| eslint-plugin-react-hooks | 5.2.0 | MIT | dev |
| eslint-plugin-react-refresh | 0.4.26 | MIT | dev |
| globals | 15.15.0 | MIT | dev |
| nitro | 3.0.260903-beta | MIT | dev |
| prettier | 3.9.6 | MIT | dev |
| typescript | 5.9.3 | Apache-2.0 | dev |
| typescript-eslint | 8.77.0 | MIT | dev |
| vite | 8.4.5 | MIT | dev |
| wrangler | 4.177.0 | MIT OR Apache-2.0 | dev |

## NuGet packages (direct)

| Package | Version | License |
| --- | --- | --- |
| Microsoft.AspNetCore.OpenApi | 8.0.30 | MIT |
| Microsoft.AspNetCore.SignalR.StackExchangeRedis | 8.0.34 | MIT |
| Microsoft.EntityFrameworkCore.Design | 8.0.11 | MIT |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.11 | PostgreSQL License |
| Swashbuckle.AspNetCore | 6.6.2 | MIT |
| Microsoft.AspNetCore.Mvc.Testing, Microsoft.AspNetCore.SignalR.Client, Microsoft.Data.Sqlite, Microsoft.EntityFrameworkCore.Sqlite, Microsoft.NET.Test.Sdk (test only) | 8.0.34 / 17.8.0 | MIT |
| xunit (test only) | 2.9.3 | Apache-2.0 |
| xunit.runner.visualstudio (test only) | 3.1.4 | MIT |
| coverlet.collector (test only) | 6.0.0 | MIT |

## shadcn/ui license (MIT)

Copyright (c) 2023 shadcn

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
