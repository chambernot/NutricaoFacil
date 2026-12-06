# Migração do LabelWise para o NutricaoFacil

A Nutrição Fácil vivia dentro do repositório **LabelWise**, que é uma API compartilhada com outros projetos (análise de rótulos por OCR, tributário, cartas Pokémon). Este repositório contém **só** a Nutrição Fácil.

O LabelWise **não foi alterado**: continua com tudo, inclusive a Nutrição Fácil, até a virada em produção terminar e ser validada.

## De onde veio

| | |
|---|---|
| Repositório de origem | `chambernot/LabelWise`, branch `master` |
| Estado em produção | commit `cdd0f6b` (igual ao `origin/master` no dia da separação) |
| Histórico aqui | 1º commit = exatamente o estado de `cdd0f6b`; 2º commit = ajustes que estavam pendentes (não enviados) no LabelWise |

## O que veio

| Camada | Conteúdo |
|---|---|
| `NutricaoFacil.Api` | 14 controllers: `WhatsApp`, `NutritionistPortal`, `AdminUsers`, `AdminGoals`, `PatientPortal`, `PatientAnalytics`, `PatientManagement`, `Professional`, `Dashboard`, `DietImport`, `SmartSubstitution`, `ProgressReport`, `Health` e `Nutrition` (só as 5 rotas de refeição). Classes de apoio: `PatientAccessTokens`, `TemplateDeliveryTracker`, `UserActivityTracker`. As 5 páginas de `wwwroot` |
| `NutricaoFacil.Application` | `NutritionService`, Modo GLP-1 (`Services/Glp1`), `WhatsAppMealResponseFormatter`, interfaces e DTOs da Nutrição Fácil, `content/glp1-tips.json` |
| `NutricaoFacil.Domain` | Entidades `Nutrition` (refeição, meta, nutricionista, histórico de conversa, esclarecimento pendente) e `Glp1` |
| `NutricaoFacil.Infrastructure` | `NutritionAgentService` (Gemini), `PatientAdherenceBackgroundService`, `WhatsAppSenderService`, `MetaMediaService`, `NutritionRepository`, `Glp1Repository`, `GetnetService` (não usado) |
| `NutricaoFacil.Shared` | `Glp1Options` |
| `tests/NutricaoFacil.Tests` | Todos os testes que já eram da Nutrição Fácil |
| `docs/` | Levantamento e templates do Modo GLP-1 |

As páginas são: `index.html` (portal da nutricionista), `admin.html` (painel do dono), `paciente.html`, `parceiros.html` (página comercial) e `politica-privacidade.html`.

## O que ficou no LabelWise

Análise de rótulo por imagem/OCR, login/JWT do app, histórico de análises, assinatura por dispositivo (`AppUser`/`Subscription`), tributário (`Empresa`, `Lead`, `Tributario`), cartas Pokémon, e as rotas de análise de rótulo que dividem o prefixo `api/nutrition` (`analyze-simple-image` e outras). Também ficaram os documentos e scripts dessa época na raiz.

## O que mudou (de propósito)

| Mudança | Motivo |
|---|---|
| Namespaces e projetos `LabelWise.*` viraram `NutricaoFacil.*` | Separação de produto. Os dados no MongoDB não guardam nome de classe, então não há efeito neles |
| `Program.cs` novo e enxuto: sem JWT, OCR, OpenCV, Azure e OpenAI | Nada disso é usado pela Nutrição Fácil. Os controllers movidos não têm `[Authorize]` |
| `NutritionController` só com as 5 rotas de refeição (`log-meal`, `meals/{userId}`, `meals/{id}`, `goals`, `daily-status/{userId}`) | O resto do controller é análise de rótulo |
| `WhatsAppController.VerifyWebhook`: `Forbid()` virou `StatusCode(403)` | Sem autenticação registrada, `Forbid()` daria erro 500. Para a Meta continua sendo 403 |
| Conexão com o MongoDB, índices e `MongoDbContext` só com o que a Nutrição Fácil usa | As coleções de rótulo e seus índices continuam sendo criados pelo LabelWise |
| `appsettings.json` **sem a string de conexão do MongoDB** e sem as seções de OCR/Azure/OpenAI/Jwt | Segredos não ficam no repositório. A conexão passa a vir só por variável de ambiente |
| `Dockerfile` sem os pacotes nativos do OpenCV | O `dotnet publish` para Linux não gera nenhum componente nativo |
| Porta local `7419`/`5419` (era `7319`/`5319`) | Permite rodar o LabelWise e este projeto ao mesmo tempo |
| Testes de fumaça novos (`Smoke`) | Provam que a montagem dos serviços está completa |

## O que continua igual

Rotas e verbos, nomes das coleções do MongoDB, nomes de todas as variáveis de ambiente, o token de verificação padrão do webhook da Meta, o fuso fixo UTC-3, a ordem de subida dos serviços em segundo plano e todo o código dos controllers e serviços (conferido arquivo por arquivo: idêntico ao original, fora a troca de namespace e a linha do `Forbid()`).

## Roteiro de virada em produção

O Render hoje publica o LabelWise (serviço `labelwise-1`). Faça a virada com o serviço antigo ainda de pé, para poder voltar atrás.

1. **Copie as variáveis de ambiente** do serviço atual. Atenção especial a `MongoDbSettings__ConnectionString`: antes a string podia estar vindo do `appsettings.json` do LabelWise (que tinha a conexão gravada); aqui ela **só** vem de variável de ambiente. Sem ela a API não sobe.
2. **Decida entre dois caminhos:**
   - **Trocar o repositório do serviço atual** (Settings → Build & Deploy → Repository) para este. O domínio `labelwise-1.onrender.com`, as variáveis e os crons continuam valendo. Para voltar atrás, aponte de novo para o LabelWise.
   - **Criar um serviço novo** a partir deste repositório, testar nele e só depois trocar o que aponta para o antigo. Nesse caso troque o domínio fixo do webhook de pagamento (veja abaixo) e atualize o webhook da Meta e os agendadores externos.
3. **Dockerfile:** o do repositório fica na raiz (`./Dockerfile`, contexto = raiz).
4. **Teste depois do deploy:**
   - `GET /api/health` responde 200;
   - `/swagger` abre e `/` abre o portal da nutricionista;
   - verificação do webhook: `GET /api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=<token>&hub.challenge=abc` devolve `abc`;
   - mande uma mensagem de teste ao bot e registre uma refeição;
   - abra o painel do dono e o portal da nutricionista com as chaves.
5. **Só depois de dias estáveis**, remova a Nutrição Fácil do LabelWise (tarefa à parte; este repositório não depende dele).

## Pendências herdadas (não alteradas na separação)

- **Domínio fixo no pagamento:** a URL do webhook da InfinitePay tem `labelwise-1.onrender.com` escrita no código (`WhatsAppController`, método `GerarLinkPagamentoInfinitePayAsync`). Se o domínio mudar, troque-o; ideal é passar para uma configuração.
- **Marca antiga:** `paciente.html` ainda mostra "LabelWise" como nome do produto para o paciente. As outras páginas dizem "Nutrição Facil".
- **Chaves padrão no código:** se `NutritionistDefaultKey` não estiver configurada, vale `nutri_secret_123`; o `broadcast-novidade` aceita `senha_secreta_123` sem `CronSecret`. Configure as duas no Render.
- **Rotas sem proteção:** `POST /api/whatsapp/send-reminder` não exige segredo, e as rotas `api/nutrition/*`, `api/patient-analytics`, `api/patients-management`, `api/professional`, `api/dashboard`, `api/diet-import`, `api/smart-substitution` e `api/progress-report` não conferem nenhuma chave (várias expõem refeições, peso e água por telefone).
- **Token de verificação:** o padrão `labelwise_verify_token_123` está no `appsettings.json`. Se o do Render for outro, o do Render prevalece.
- **Credencial antiga:** a string do MongoDB que estava no `appsettings.json` do LabelWise continua no histórico do Git desse repositório. Troque a senha no Atlas.
