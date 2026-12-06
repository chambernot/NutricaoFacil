# Nutrição Fácil

Assistente nutricional no WhatsApp para pessoas (B2C) e para pacientes de nutricionistas (B2B), com:

- **Bot do WhatsApp** (webhook da Meta): registra refeições, água, peso e treino por texto, áudio ou foto, com IA (Gemini).
- **Portal da nutricionista** (`/`): prescrição de dieta, pacientes e consumo.
- **Painel do dono** (`/admin.html`): usuários, atividade, envio de templates e parceiros.
- **Página do paciente** (`/paciente.html?token=...`) e **página comercial** (`/parceiros.html`).
- **Modo GLP-1** (em teste): acompanhamento de quem usa medicamento GLP-1, só para os telefones de `Glp1:AllowedPhones`.
- **Pagamento** por link de checkout da InfinitePay (Premium liberado pelo webhook).

API em .NET 10 (ASP.NET Core), MongoDB, Google Gemini e WhatsApp Cloud API (Meta). Publicada no Render por Docker.

> Este projeto nasceu dentro do repositório **LabelWise** e foi separado em 2026-12. Veja [docs/migracao-do-labelwise.md](docs/migracao-do-labelwise.md).

## Estrutura

```
NutricaoFacil.sln
Dockerfile                      imagem de produção (contexto = raiz do repositório)
src/
  NutricaoFacil.Api             controllers, Program.cs e as páginas HTML (wwwroot)
  NutricaoFacil.Application     interfaces, regras (refeição, Modo GLP-1) e DTOs
  NutricaoFacil.Domain          entidades (refeição, meta, GLP-1...)
  NutricaoFacil.Infrastructure  MongoDB, Gemini, WhatsApp/Meta, serviço de adesão em segundo plano
  NutricaoFacil.Shared          opções de configuração (Glp1Options)
tests/
  NutricaoFacil.Tests           testes de unidade e testes de fumaça da API (xUnit)
docs/                           levantamentos e textos de templates
```

## Rodar localmente

Requisitos: SDK do .NET 10.

Nenhum segredo fica no repositório. Configure pelo `dotnet user-secrets` (ou por variáveis de ambiente):

```powershell
cd src/NutricaoFacil.Api
dotnet user-secrets set "MongoDbSettings:ConnectionString" "<string de conexão do MongoDB>"
dotnet user-secrets set "GeminiApiKey" "<chave do Gemini>"
dotnet run
```

Swagger: https://localhost:7419/swagger · Portal: https://localhost:7419/

> Use um banco de **desenvolvimento**. Apontar o ambiente local para o banco de produção grava dados reais.

## Testes

```powershell
dotnet test NutricaoFacil.sln
```

Os testes de fumaça (`tests/NutricaoFacil.Tests/Smoke`) sobem a API inteira em memória, sem MongoDB, e conferem que todos os controllers são criados pelo container, que as rotas aparecem no Swagger e que as páginas HTML são servidas.

## Docker

```powershell
docker build -t nutricaofacil-api .
docker run -p 8080:8080 -e MongoDbSettings__ConnectionString="..." -e GeminiApiKey="..." nutricaofacil-api
```

## Configuração

Em produção tudo vem de variáveis de ambiente (dois sublinhados no lugar dos dois-pontos: `InfinitePay__ApiKey`).

| Variável | Obrigatória | Para quê |
|---|---|---|
| `MongoDbSettings__ConnectionString` | Sim | Conexão com o MongoDB. Sem ela a API não sobe |
| `MongoDbSettings__DatabaseName` | Não | Padrão do `appsettings.json`: `hcanutricao_dev` |
| `GeminiApiKey` | Sim | IA do bot (refeições, metas, áudio, treino) |
| `Model` | Não | Modelo Gemini (padrão `gemini-3.1-flash-lite`) |
| `Gemini__Endpoint` | Não | Endpoint compatível com OpenAI (padrão: Google) |
| `MetaWhatsApp__AccessToken` | Sim | Envio de mensagens e download de mídia |
| `MetaWhatsApp__PhoneNumberId` | Sim | Número do WhatsApp Business |
| `MetaWhatsApp__VerifyToken` | Não | Token de verificação do webhook (padrão no `appsettings.json`) |
| `MetaWhatsApp__TemplateLembreteRegistro` | Não | Nome do template de lembrete de registro |
| `InfinitePay__ApiKey` | Sim | Criação dos links de pagamento |
| `InfinitePay__Handle` | Não | InfiniteTag da conta (padrão no `appsettings.json`) |
| `InfinitePay__WebhookSecret` | Recomendada | Segredo no caminho da URL do webhook de pagamento |
| `AdminSecret` | Sim | Cabeçalho `X-Admin-Secret` do painel do dono |
| `CronSecret` | Sim | Cabeçalho `X-Cron-Secret` dos crons |
| `NutritionistDefaultKey` | Sim | Chave mestre do portal da nutricionista (`X-Nutri-Key`) |
| `Glp1__AllowedPhones__0`, `__1`... | Não | Telefones (só dígitos) liberados no Modo GLP-1 |
| `ApplicationInsights__ConnectionString` | Não | Telemetria |
| `Cors__AllowedOrigins__0`... | Não | Origens liberadas fora do desenvolvimento |

## Endpoints principais

| Área | Rotas |
|---|---|
| Bot | `GET/POST /api/whatsapp/webhook` (verificação e mensagens) |
| Pagamento | `GET /api/whatsapp/ir-para-pagamento`, `POST /api/whatsapp/infinitepay-webhook[/{token}]` |
| Crons (`X-Cron-Secret`) | `POST /api/whatsapp/send-daily-reminders`, `send-water-reminders`, `send-end-of-day-feedback`, `send-trial-reminders`, `send-expired-offers`, `send-glp1-reminders?tipo=lembrete\|alerta` |
| Portal da nutricionista (`X-Nutri-Key`) | `/api/nutritionist/*` |
| Painel do dono (`X-Admin-Secret`) | `/api/admin/users`, `/api/admin/goals` |
| Paciente (token de 30 dias) | `GET /api/patient/dashboard?token=` |
| Refeições e metas | `/api/nutrition/*` |
| Saúde | `GET /api/health` |

Os horários dos crons são configurados no agendador externo, não neste repositório. O Modo GLP-1 usa `tipo=lembrete` às 9h e `tipo=alerta` às 21h (Brasília); veja [docs/glp1-templates.md](docs/glp1-templates.md).

## Documentação

- [docs/migracao-do-labelwise.md](docs/migracao-do-labelwise.md): o que veio, o que ficou, o que mudou e o roteiro de virada em produção.
- [docs/pagamento-infinitepay.md](docs/pagamento-infinitepay.md): como funciona o pagamento.
- [docs/glp1-context.md](docs/glp1-context.md): levantamento do projeto feito para o Modo GLP-1.
- [docs/glp1-templates.md](docs/glp1-templates.md): textos dos templates do Modo GLP-1 para a Meta.
