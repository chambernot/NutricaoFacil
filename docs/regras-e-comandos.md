# Regras, funcionalidades e comandos do Nutrição Fácil

Levantamento feito a partir do código (2026-12-10). Descreve o que o sistema **faz hoje**, não o que deveria fazer. Onde o comportamento é uma limitação ou risco, aparece marcado com **⚠️**.

Convenções: "dia" = dia de Brasília (UTC-3 fixo, sem horário de verão). Telefones são só dígitos com DDI (ex.: `5511987654321`).

## Índice

1. [Quem é quem: tipos de usuário e planos](#1-quem-é-quem-tipos-de-usuário-e-planos)
2. [Comandos do bot (WhatsApp)](#2-comandos-do-bot-whatsapp)
3. [Cadastro inicial (onboarding)](#3-cadastro-inicial-onboarding)
4. [Registro de refeição, água, peso e treino](#4-registro-de-refeição-água-peso-e-treino)
5. [Regras da IA](#5-regras-da-ia)
6. [Teste grátis, limites e pagamento](#6-teste-grátis-limites-e-pagamento)
7. [Modo GLP-1](#7-modo-glp-1)
8. [Mensagens automáticas (crons)](#8-mensagens-automáticas-crons)
9. [Painel do dono (admin.html): ações de administração](#9-painel-do-dono-adminhtml-ações-de-administração)
10. [Portal da nutricionista (B2B)](#10-portal-da-nutricionista-b2b)
11. [Página do paciente](#11-página-do-paciente)
12. [Rotas da API por nível de proteção](#12-rotas-da-api-por-nível-de-proteção)
13. [Chaves e variáveis de ambiente](#13-chaves-e-variáveis-de-ambiente)
14. [O que NÃO existe (lacunas)](#14-o-que-não-existe-lacunas)

---

## 1. Quem é quem: tipos de usuário e planos

O tipo de cada pessoa é decidido pela coleção `Nutrition_Patients` (campo `ProfessionalId`) e `B2C_Trial_Users` (campos `Premium`, `Partner`, `TrialStartDate`).

| Plano | Como a pessoa chega | Limites | Como sai |
|---|---|---|---|
| **Trial** (B2C) | Manda a 1ª mensagem ao bot | 15 dias; 4 análises de IA por dia | Passa dos 15 dias: bloqueado até assinar |
| **Trial expirado** | 15 dias depois da 1ª mensagem, sem pagar | Só recebe a oferta de assinatura; mídia (áudio/foto) bloqueada | Assinando (`assinar`) |
| **Premium** (B2C pago) | Paga o link da InfinitePay (R$ 29,90) | Sem limite de IA, sem expiração de teste | ⚠️ Não há expiração nem cobrança recorrente no código (ver seção 14) |
| **Parceiro** | O dono libera no painel (`admin.html`) | Igual Premium, sem pagar, sem expiração | O dono remove a parceria no painel |
| **B2B** (paciente de nutricionista) | A nutricionista cadastra a dieta do telefone dele no portal | Sem limite de IA nem expiração de teste; a nutricionista tem teto de pacientes | A nutricionista exclui o paciente no portal |
| **Sem plano** | Aparece nas bases sem registro de teste | — | — |

Ordem de classificação no painel do dono: B2B, depois Parceiro, depois Premium, depois Trial/Trial expirado.

---

## 2. Comandos do bot (WhatsApp)

O bot normaliza o texto antes de comparar: tira pontuação, deixa minúsculo e aceita acentos ou não (`remover`, `Remover!` e `REMOVER` são iguais). Funciona por texto; áudio é transcrito e entra pelo mesmo caminho; os botões e listas interativos da Meta usam o título como texto.

A ordem abaixo é a ordem em que o bot testa. O primeiro que casar responde.

### 2.1 Comandos gerais

| O que a pessoa escreve | O que acontece |
|---|---|
| `resumo`, `relatorio`, `resumo do mes`, `resumo diario`, `progresso`, `painel` | Painel do dia (calorias, proteína, carboidrato, gordura, água, com barras) e acumulado do mês (dias ativos, média, total, balanço, gasto em treino). Quem está no Modo GLP-1 recebe o resumo próprio do modo (proteína e água) |
| `minha dieta`, `cardapio`, `menu`, `dieta` | Envia o **link mágico** da página do paciente. O link é pessoal e vale **30 dias**; cada pedido cria um token novo |
| `meta`, `perfil`, `configurar`, `ajustar` | Reinicia o cadastro inicial (objetivo, dados físicos, restrições, aversões) e recalcula as metas com IA. Só para B2C (Trial, Parceiro e Premium não-B2B) |
| `assinar`, `pagar`, `plano`, `assinatura` | Gera um link de pagamento da InfinitePay (R$ 29,90) e envia um link de rastreio de clique |
| `ja paguei`, `paguei`, `fiz o pix`, `ja fiz o pix`, `fiz o pagamento`, `pago` | Resposta de espera: "aguardando confirmação do sistema". **Não libera nada**; quem libera é o webhook da InfinitePay |
| `substituir X`, `trocar X` (ex.: `substituir frango por patinho`) | A IA sugere alternativas ao alimento X dentro do que ainda falta no dia, respeitando restrições e aversões. Conta como 1 uso de IA no teste |
| `quero ver a novidade` | Texto fixo com as novidades do app (resposta ao template de novidade) |
| `agora nao` | "Sem problemas!" (resposta ao botão de template) |
| `oi`, `ola`, `tudo bem`, `bom dia`, `boa tarde`, `boa noite`, `eae`, `hey`, `obrigado`, `obrigada`, `valeu` | Saudação com as dicas de uso. Só casa com a frase **inteira** |

### 2.2 Remover refeição

Só mexe nas refeições de **hoje**. A lista é ordenada pelo horário, numerada a partir de 1.

| O que a pessoa escreve | O que acontece |
|---|---|
| `remover`, `apagar`, `excluir`, `deletar`, `listar refeicoes`, `remover refeicao` (e variações com letras repetidas ou erros comuns, como `rrmover`, `rmover`) | Lista as refeições de hoje com número e hora |
| `remover 2`, `apagar 2`, `excluir 2`, `deletar 2` | Remove a refeição de número 2 e mostra o novo saldo de calorias |
| `remover arroz`, `apagar jantar` | Remove a **primeira** refeição de hoje cujo nome ou tipo contém a palavra |
| **Um número sozinho** (`2`) | ⚠️ Também remove a refeição de número 2. Qualquer número isolado, fora do cadastro e fora do Modo GLP-1, é lido como remoção |
| Número ou nome que não existe | "Número ou refeição inválida. Diga *remover* para ver a lista" |

Treinos entram na mesma lista (são gravados como refeições com calorias negativas), então também podem ser removidos assim.

### 2.3 Registros por frase livre

| Exemplo | O que acontece |
|---|---|
| `tomei 600 ml de água`, `bebi 2 copos de água`, `1 garrafa de água` | Soma à água do dia. Sem volume: 250 ml. Copo = 250 ml; garrafa = 250 ml por unidade ⚠️ (garrafa é tratada como 250 ml) |
| `tomei mais 600 ml` (só o volume, sem dizer o quê) | O bot **pergunta** o que foi bebido. Se responder `água`, soma na hidratação; se disser outra bebida, calcula as calorias |
| `peso 72kg`, `estou com 72 kg`, qualquer texto com `kg` e número | Registra o peso. ⚠️ Guarda **um peso por dia**: o novo substitui o do mesmo dia |
| `treinei`, `corri 5km`, `30 min de caminhada`, `musculação`, `academia`… sem palavras de comida | Estima as calorias gastas e grava como bônus (calorias negativas) |
| `esqueci de registrar o azeite`, `corrigir`, `errei`, `adiciona`, `tira`, `remova`… | **Modo correção**: refaz a última refeição (não-treino) do dia com o ajuste e substitui a anterior |
| Foto, áudio ou texto descrevendo o que comeu | Registra a refeição (ver seção 4) |
| Texto que não parece refeição | "Não consegui identificar uma refeição no seu texto", com orientação |

### 2.4 Comandos do Modo GLP-1 (só telefones liberados)

Ver seção 7. Para telefones fora da lista `Glp1:AllowedPhones`, nenhum desses comandos é reconhecido; a mensagem segue o fluxo normal.

---

## 3. Cadastro inicial (onboarding)

Vale para B2C. Na **primeira mensagem** de uma pessoa nova, cria-se o registro de teste (15 dias) e começa o cadastro:

| Passo | Pergunta | Resposta aceita |
|---|---|---|
| 1 de 4 | Objetivo | `1` Emagrecimento, `2` Hipertrofia, `3` Manutenção. Outra resposta: repete a pergunta |
| 2 de 4 | Peso, altura, idade, sexo e atividade física, numa mensagem | Texto livre. A IA calcula calorias, proteína, carboidrato, gordura e água e mostra as metas |
| 3 de 4 | Alergias, intolerâncias ou restrição médica | Texto livre ou `Nenhuma` |
| 4 de 4 | Aversões (comida de que não gosta) | Texto livre ou `Nenhuma` |

Ao terminar, grava o perfil (`Nutrition_Patients`, com `ProfessionalId = b2c_autonomous_user`) e a meta (`DailyGoals`) e libera os registros.

- `cancelar`, `sair` ou `voltar` durante o cadastro: se a pessoa **já tinha metas**, o cadastro é cancelado e as metas antigas ficam; se é o **primeiro acesso**, o bot pede para terminar (não deixa sair).
- `meta` (ou `perfil`, `configurar`, `ajustar`) reinicia o cadastro a qualquer momento.
- **Parceiro** cadastrado pelo painel antes de falar com o bot recebe uma boas-vindas própria ("acesso de parceiro liberado") e começa já no passo 1.
- **B2B** não passa por cadastro: as metas vêm da nutricionista.

---

## 4. Registro de refeição, água, peso e treino

**Refeição** (texto, áudio ou foto):

1. Áudio é transcrito (Gemini); foto é baixada e enviada à IA.
2. A IA devolve itens, calorias, macros e tipo da refeição (Café da Manhã, Almoço, Lanche, Jantar, Ceia).
3. O total gravado é **sempre a soma dos itens**, não o total que a IA declarou.
4. A resposta mostra a refeição, o saldo do dia (consumido, meta, faltam) e sugestões para a próxima refeição, além da **sequência** (ofensiva) em dias.
5. Se a IA falhar, **nada é gravado** (não inventa refeição).
6. Contexto: o bot usa as últimas 6 mensagens da conversa para entender respostas curtas.

**Quando o bot pergunta em vez de registrar** (regra do projeto: não adivinhar nem estimar). A IA faz uma pergunta curta e guarda a mensagem como pendente; a próxima resposta da pessoa completa o registro. Acontece quando:

- não dá para saber o que foi consumido (`comi um lanche`, `bebi 600 ml`, `tomei mais um`);
- o alimento é genérico e as calorias variam muito (`um suco`, `um doce`, `uma marmita`, `um prato de comida`);
- falta a quantidade e não há porção padrão óbvia (`arroz`, `macarrão`, `carne`, `batata frita`);
- a mensagem é confusa ou incompleta;
- o que foi dito **quebra o protocolo clínico** da nutricionista (o paciente é alertado).

Porções padrão aceitas sem perguntar: 1 banana, 1 ovo, 1 pão francês, 1 fatia de queijo, 1 copo de leite.

**Quantidades informadas** (`150g de frango`): a IA é obrigada a usar exatamente o valor dito, sem multiplicar, duplicar ou acrescentar alimentos não citados.

**Água:** meta do usuário (a da dieta); sem meta, 2.500 ml. Cada registro é uma linha em `WaterLogs`.

**Treino:** gasto estimado pela IA com base no último peso registrado (sem peso: 70 kg). Vários exercícios na mesma frase viram um total. É gravado com calorias negativas e entra no saldo do dia: `saldo líquido = ingerido − gasto`.

**Sequência (ofensiva):** um dia conta quando há refeição registrada e o saldo líquido fica entre **70% e 110%** da meta calórica. A sequência olha os últimos 60 dias.

**Fuso:** o dia vira à meia-noite de Brasília.

---

## 5. Regras da IA

| Regra | Detalhe |
|---|---|
| Dois modos | Registro (descreveu o que comeu) e Conselho/SOS (fez uma pergunta; a resposta usa o saldo calórico do dia) |
| Protocolo clínico | Texto da nutricionista, **regra absoluta**: a IA nunca sugere alimento proibido, mesmo faltando macro |
| Restrições e aversões | Entram em toda resposta e sugestão |
| Perguntar em vez de adivinhar | Ver seção 4 |
| 0 kcal | Só para o que realmente não tem caloria (água, café ou chá sem açúcar) |
| Falha da IA | Mensagem "serviços de IA estão instáveis"; nada é gravado nem fica como pendência |
| Modo GLP-1 | Regras de segurança próprias (seção 7.5) |

Modelo e endpoint: variáveis `Model` (padrão `gemini-3.1-flash-lite`) e `Gemini__Endpoint`.

---

## 6. Teste grátis, limites e pagamento

### 6.1 Teste

| Regra | Valor |
|---|---|
| Duração | **15 dias** a partir da 1ª mensagem |
| Limite diário | **4 análises de IA por dia** (refeição, foto, áudio, substituição e treino contam; comandos simples como `resumo`, `remover`, `minha dieta`, água e peso **não** contam) |
| Dia | Zera à meia-noite de Brasília |
| Teste expirado | Texto e mídia recebem a oferta de assinatura; áudios e fotos nem chegam a ser processados (economiza IA) |
| Quem **não** tem limite | Premium, Parceiro e B2B |

Ao atingir o limite diário, o bot envia um link de assinatura. Ao expirar, envia o link e avisa que a liberação depende da confirmação do pagamento.

### 6.2 Pagamento (InfinitePay)

Detalhes técnicos em [pagamento-infinitepay.md](pagamento-infinitepay.md).

1. `assinar` gera um link de checkout (R$ 29,90, "Nutrição Fácil - Assinatura Mensal") e guarda o rastreio em `PaymentTracking` (status `Sent`).
2. A pessoa recebe um link de rastreio (`/api/whatsapp/ir-para-pagamento?phone=...`). O clique marca `Clicked` e redireciona ao checkout.
3. Quando o pagamento é aprovado, a InfinitePay chama o webhook (`POST /api/whatsapp/infinitepay-webhook[/{segredo}]`). O sistema marca `Premium = true`, grava `Paid` e envia "Pagamento Confirmado".
4. Segurança do webhook: aceita se (a) não há segredo configurado, ou (b) o segredo na URL confere, ou (c) o `order_nsu` bate com um link gerado por nós, ou (d) há um link pendente antigo sem proteção.

⚠️ O domínio do webhook está fixo no código como `labelwise-1.onrender.com` (ver pendência 2 do projeto). ⚠️ O Premium não é desligado nunca por falta de pagamento nem por cancelamento.

---

## 7. Modo GLP-1

Em teste. Só vale para os telefones de `Glp1:AllowedPhones`. Para os demais, tudo segue como antes.

### 7.1 Comandos

O bot ignora espaços, hífens e acentos: `glp1 status`, `GLP-1 Status` e `glp1status` são iguais.

| Comando | O que faz |
|---|---|
| `glp1` (ou `modo glp1`) | Primeira vez: inicia a ativação. Ativo: mostra as metas e a lista de comandos. Desativado: reativa direto, sem repetir as perguntas. Ativação em andamento: continua de onde parou |
| `glp1 status` | Mostra todos os dados do modo (ativo, consentimento, medicamento, dose, dia, altura, sexo, metas, lembretes, proteína e água de hoje, sintomas e alertas) |
| `glp1 atualizar` | Refaz medicamento, dose e dia da aplicação. Não repete consentimento nem dados corporais. `cancelar` mantém os dados atuais |
| `sair glp1` | Desativa o modo, **mantém os dados**. Durante a ativação, cancela a ativação |
| `parar lembretes glp1` | Para os lembretes (opt-out) |
| `voltar lembretes glp1` | Volta a receber os lembretes |
| `glp1 testar lembrete` | Envia na hora o lembrete de aplicação para o próprio número |
| `glp1 testar alerta` | Envia na hora o alerta de ingestão baixa e **grava um alerta de teste** para a nutricionista |
| `glp1 reset` | **Apaga todos os dados GLP-1** da pessoa (perfil, sintomas, alertas). Sem confirmação |
| `glp1 qualquercoisa` | Lista os comandos ("não reconheci esse comando") |

### 7.2 Ativação (passo a passo)

Cada etapa aceita `cancelar` (na primeira ativação, apaga tudo).

| Etapa | Pergunta | Respostas |
|---|---|---|
| Consentimento | "Você autoriza?" | `SIM` continua; `NÃO` apaga e encerra ("não guardei nada") |
| Acompanhamento médico | "Seu tratamento tem acompanhamento médico?" | `SIM` continua; `NÃO` **encerra sem ativar**, orienta procurar médico e mantém o Nutrição Fácil normal |
| Medicamento | Lista numerada | `1` Semaglutida (Ozempic, Wegovy), `2` Tirzepatida (Mounjaro), `3` Liraglutida, `4` Outro. Também aceita o nome |
| Dose | Texto livre, só para registro | Qualquer texto com letra ou número (até 60 caracteres). O bot **nunca** comenta a dose |
| Dia da aplicação | Lista | `1` domingo … `7` sábado, ou o nome do dia |
| Dados corporais | Peso, altura e sexo | Numa mensagem ou aos poucos; o bot pergunta só o que falta |

Respostas de SIM aceitas: `sim`, `s`, `autorizo`, `aceito`, `tenho`, `claro`. De NÃO: `nao`, `n`, `nao autorizo`, `nao aceito`, `nao tenho`.

Durante a ativação **toda** mensagem pertence à ativação: um número ou um texto com `kg` não vai para "remover refeição" nem para o registro de peso.

### 7.3 Metas calculadas (sem IA)

| Meta | Regra | Padrão |
|---|---|---|
| Proteína | peso × 1,2 g/kg, limitada entre 80 e 120 g | `ProteinGPerKg`, `ProteinMinG`, `ProteinMaxG` |
| Piso calórico | fixo, 1.200 kcal ("mínimo", não "meta") | `CalorieFloorKcal` |
| Água | peso × 35 ml | `WaterMlPerKg` |

Registrar um novo peso (`peso 70kg`, entre 30 e 300 kg) recalcula as metas e avisa se mudaram.

No modo, as mensagens **não** orientam por saldo calórico ("faltam X kcal"): o foco é proteína, água e o piso.

### 7.4 Sintomas e sinais de alerta

Detectados por palavras-chave (sem IA), em texto ou áudio já transcrito, só para quem tem o modo ativo.

| Sintoma | Exemplos de palavras |
|---|---|
| Enjoo | enjoo, enjoada, náusea, ânsia de vômito |
| Vômito | vômito, vomitei |
| Intestino preso | intestino preso/travado, prisão de ventre, constipação |
| Diarreia | diarreia, intestino solto |
| Azia/refluxo | azia, refluxo, queimação |
| Falta de apetite | sem fome, sem apetite, perdi o apetite, não tenho fome |

Negações são respeitadas (`não estou enjoada` não registra).

- **Sintoma comum:** grava, responde "Anotei: X" com **uma dica** de `glp1-tips.json`, escolhida respeitando as restrições e aversões da pessoa. Se a mensagem também fala de comida (`comi pizza e fiquei enjoada`), a refeição é registrada normalmente e a anotação vai no fim da resposta.
- **Sinal de alerta:** vômito que não para, sangue, desmaio, dor abdominal forte, não conseguir beber água, urina muito escura, tremor com suor frio, confusão. Tem **prioridade sobre tudo**: grava o sintoma como alerta, cria um alerta para a nutricionista, responde para procurar avaliação médica e **não** dá dica alimentar nem registra refeição.

⚠️ As dicas são provisórias e precisam de revisão de nutricionista.

### 7.5 Regras de segurança da IA no modo

1. **Nunca** recomendar, ajustar, comentar ou comparar dose; nunca sugerir iniciar, pausar, trocar ou parar o medicamento (a resposta é que a decisão é do médico).
2. Priorizar proteína distribuída, refeições menores e frequentes, hidratação e fibras aos poucos.
3. **Nunca** incentivar comer menos, pular refeição ou jejum.
4. Diante de sinal de alerta, orientar avaliação médica.
5. Respeitar restrições, aversões e protocolo clínico.
6. Respostas curtas. A dose **nunca** vai no contexto da IA.

### 7.6 Lembretes e alertas automáticos

`POST /api/whatsapp/send-glp1-reminders?tipo=lembrete|alerta` (cabeçalho `X-Cron-Secret`).

| Tipo | Quando | Regra |
|---|---|---|
| `lembrete` | 9h (Brasília) | Para quem tem o dia da aplicação igual a hoje |
| `alerta` | 21h (Brasília) | Ingestão baixa: hoje, ontem e anteontem **todos com refeição registrada** e a média dos 3 dias abaixo de **50% da proteína** ou abaixo do **piso calórico**. Cria um alerta para a nutricionista. Máximo de 1 alerta a cada 3 dias por pessoa |

Regras comuns: só quem tem o modo ativo, ativação concluída e sem opt-out; **1 envio de cada tipo por pessoa por dia**. Dentro de 24 h da última mensagem da pessoa, vai texto livre; fora dela, vai o template aprovado (`glp1_lembrete_aplicacao`, `glp1_alerta_ingestao`, 1 variável cada; ver [glp1-templates.md](glp1-templates.md)).

Parâmetros de teste: `dryRun=true` (só lista quem receberia), `phone=55...` (só esse telefone), `forceTemplate=true` (só com `phone`; usa o template mesmo dentro de 24 h).

### 7.7 Para a nutricionista

No portal: selo "GLP-1" e ponto vermelho nos pacientes com alerta não visto; resumo de 7, 30 ou 90 dias (refeições, água, peso, sintomas, alertas); botão para marcar o alerta como visto. A auditoria de adesão usa o **piso GLP-1** (e não 70% da meta) para decidir se o dia foi "abaixo".

---

## 8. Mensagens automáticas (crons)

Dois modos de disparo, que podem coexistir porque as rotas se protegem contra envio repetido:

1. **Agendador interno da API** (`Agendador__Habilitado=true`, desligado por padrão): a própria aplicação dispara as tarefas nos horários configurados. Horários padrão (Brasília): GLP-1 lembrete 09:00, lembrete diário 09:30 e 12:00, oferta de fim de teste 10:00, resumo de fim de dia 20:30, GLP-1 alerta 21:00. Também aceita `lembrete-agua` e `lembrete-trial`, por lista configurada. Uma tarefa que passa do horário mais 30 minutos de tolerância fica para o dia seguinte. Em serviço que dorme (Render gratuito), nada dispara.
2. **Agendador externo**, chamando as rotas abaixo com `POST` e o cabeçalho `X-Cron-Secret` igual a `CronSecret`.

**Quem recebe:** as mensagens automáticas por template (lembrete diário, água, resumo de fim de dia, campanha do teste e oferta de fim de teste) vão **só para quem usa por conta própria**. Pacientes acompanhados por nutricionista e parceiros **não recebem**. Quem paga por conta própria (Premium) recebe. O Modo GLP-1 tem lista própria (`Glp1:AllowedPhones`) e não passa por esse filtro.

| Rota | O que envia | Para quem | Controle de repetição |
|---|---|---|---|
| `/api/whatsapp/send-daily-reminders` | Template `lembrete_diario_nutri` (café da manhã até 10h59, almoço 11h-15h59, jantar 16h em diante) | Todos com meta cadastrada ou teste ativo; pula teste expirado | 1 vez por refeição por dia |
| `/api/whatsapp/send-water-reminders` | Template `lembrete_agua` com quanto falta em ml | Mesmo grupo; **só se ainda não bateu a meta de água**; só entre 9h e 20h59 | 1 vez por hora |
| `/api/whatsapp/send-end-of-day-feedback` | Resumo motivacional do dia, escrito pela IA (GLP-1: resumo próprio, sem IA) | Mesmo grupo; pula teste expirado | 1 vez por dia |
| `/api/whatsapp/send-trial-reminders` | Lembrete de registro (template `lembrete_registro_refeicoes`; se a Meta recusar, usa `trial_engajamento`) | Trial nos **dias 3, 7 e 13**, que ainda não falaram com o bot hoje | 1 vez por dia de campanha por pessoa |
| `/api/whatsapp/send-expired-offers` | Template `oferta_fim_trial` | Teste expirado, não-Premium | 1 vez por pessoa (`ExpiredOfferSent`) e 1 execução por dia |
| `/api/whatsapp/send-glp1-reminders` | Ver seção 7.6 | Telefones GLP-1 | Ver seção 7.6 |
| `/api/whatsapp/broadcast-novidade` (cabeçalho `X-Admin-Secret`) | Template `alerta_novidade_app` | **Todos** os usuários de teste | Sem controle ⚠️ |
| `/api/whatsapp/send-reminder?phone=&userName=&mealTime=` | Template `lembrete_diario_nutri` para um telefone | Um telefone | ⚠️ **Sem segredo** |

**Serviço interno (sem cron):** a auditoria de adesão roda a cada 6 horas e atualiza o `ClinicalStatus` de cada paciente: **Inativo** (sem refeição em 7 dias, ou 4+ dias sem registrar), **Atenção** (2+ dias sem registrar, ou mais da metade dos dias abaixo de 70% da meta calórica ou do piso GLP-1) ou **Em Dia**.

---

## 9. Painel do dono (admin.html): ações de administração

Tudo exige o cabeçalho `X-Admin-Secret` igual a `AdminSecret` (sem `AdminSecret` configurada, devolve 503).

| Ação | Rota | O que faz |
|---|---|---|
| Verificar a chave | `GET /api/admin/users/verify` | Confere se a chave está certa |
| Listar usuários | `GET /api/admin/users?diasInativo=7&minDiasUsoIntenso=5` | Todos os telefones com plano, status, segmento, frequência de uso, onboarding, trial, último template e parceria |
| Enviar template | `POST /api/admin/users/send-template` | Envia um template aprovado a 1 a **100** telefones. Corpo: `phones`, `templateName`, `parameters`, `segment`, `skipIfSentWithinDays` |
| Ver envios | `GET /api/admin/users/sends?limit=50` | Últimos envios, com o andamento da entrega (aceito, enviado, entregue, lido, falhou) |
| **Liberar parceiro** | `POST /api/admin/users/{phone}/partner` | Dá acesso Premium sem pagar e sem expiração. Corpo: `name`, `note`. Se a pessoa nunca falou com o bot, o cadastro nasce liberado com boas-vindas de parceiro |
| **Remover parceiro** | `DELETE /api/admin/users/{phone}/partner` | Tira a parceria. A pessoa **continua Premium** se já tinha pago ou era Premium antes; senão volta às regras do teste (e, se o teste acabou, precisa assinar) |
| Definir metas de um usuário | `POST /api/admin/goals/set-target` | Corpo: `phone`, `calories`, `protein`, `carbs`, `fat`. Cria ou atualiza a meta |

**Status calculados no painel**

| Status | Regra |
|---|---|
| Ativo | Interagiu há menos de 3 dias |
| Em risco | Entre 3 dias e o limite de inatividade (padrão 7) |
| Inativo | Mais dias sem interação que o limite |
| Sem interação | Nunca interagiu |

| Segmento (para campanhas) | Regra |
|---|---|
| `nunca_usou` | Trial ou trial expirado, sem nenhuma refeição |
| `trial_acabou_uso_intenso` | Trial expirado com pelo menos `minDiasUsoIntenso` dias com refeição (padrão 5) |
| `usou_e_parou` | Já registrou refeição e está sem interagir há 3+ dias |

| Frequência (30 dias) | Regra |
|---|---|
| Sem uso | 0 dias ativos |
| Baixa | Menos de 5 |
| Média | De 5 a 14 |
| Alta | 15 ou mais |

**Variáveis aceitas nos parâmetros do template:** `{nome}`, `{telefone}`, `{dias_sem_uso}`, `{dias_ativos}`, `{refeicoes}`, `{dia_trial}`, `{plano}`. A Meta recusa variável vazia, com quebra de linha ou mais de 4 espaços seguidos (o sistema ajusta).

**Reenvio:** com `skipIfSentWithinDays`, o sistema pula quem já recebeu o mesmo template (enviado, entregue ou lido, ou aceito há menos de 10 minutos).

**Cadastro e limite de nutricionistas** (também com `X-Admin-Secret`):

| Ação | Rota |
|---|---|
| Cadastrar nutricionista | `POST /api/nutritionist/register` (`name`, `email`, `apiKey` opcional) |
| Mudar o limite de pacientes | `PUT /api/nutritionist/admin/update-limit/{nutritionistId}` (`newMaxPatients`) |

---

## 10. Portal da nutricionista (B2B)

Acesso por cabeçalho `X-Nutri-Key`. Há dois tipos de chave:

| Chave | Alcance | Limite de pacientes |
|---|---|---|
| **Mestre** (`NutritionistDefaultKey`) | Vê e altera **todos** os pacientes | 999 |
| **Da nutricionista** (cadastrada no painel do dono) | Só os pacientes com dieta cadastrada por ela (a "carteira") | O valor cadastrado; se for zero ou menos, 30 |

| Ação | Rota | Regra |
|---|---|---|
| Verificar a chave | `GET /api/nutritionist/verify-key` | Chave inválida ou nutricionista inativa: 401 |
| Listar pacientes | `GET /api/nutritionist/patients` | Metas, objetivo, protocolo, status clínico (Em Dia, Atenção, Inativo), selo GLP-1 e alerta não visto |
| Cadastrar ou atualizar a dieta | `POST /api/nutritionist/confirm` e `/import-diet` | Cria o paciente (calorias, macros, restrições, aversões, plano, protocolo clínico) ou atualiza. **Ao criar**, confere o limite: `Limite atingido (X/Y)` |
| Extrair a dieta de documento | `POST /api/nutritionist/extract` | A IA lê texto ou imagem do plano e devolve as metas para revisão |
| Gerar cardápio com IA | `POST /api/nutritionist/generate-meal-plan` | Monta o cardápio respeitando restrições e protocolo |
| Histórico do paciente | `GET /api/nutritionist/patient-logs/{phone}?startDate=&endDate=` | Refeições do período. Só da carteira (senão 403) |
| Relatório pré-consulta | `GET /api/nutritionist/patient-report/{phone}` | HTML com 30 dias, pronto para imprimir. Só da carteira |
| Resumo GLP-1 | `GET /api/nutritionist/glp1/{phone}?days=7\|30\|90` | Só da carteira; período diferente de 7, 30 ou 90: 400 |
| Marcar alerta visto | `POST /api/nutritionist/glp1/{phone}/alerts/{id}/seen` | Só da carteira |
| **Excluir paciente** | `DELETE /api/nutritionist/patient/{phone}` | Apaga a meta, **todas as refeições** e o cadastro do paciente. Só da carteira. Não é reversível |

**Como o paciente entra:** não existe "convite" no código. O paciente passa a ser B2B quando a nutricionista cadastra a dieta **com o número de WhatsApp dele**; a partir daí, ao falar com o bot desse número, ele não tem teste nem limites e usa a dieta da nutricionista. O comando `minha dieta` envia o link da página dele.

**Rotas auxiliares** (sem proteção, ver seção 12): arquivar paciente (`POST /api/patients-management/{phone}/archive?archive=true|false`, arquivado "não consome o limite ativo" e some do recálculo), recalcular status (`POST /api/patients-management/recalculate-statuses?nutritionistId=`), cartões do painel (`GET /api/dashboard/summary`, `GET /api/dashboard/attention-list`).

**Regras de status (motor manual):** sem refeição há 3 dias ou mais, **Inativo**; 2 dias, **Atenção**; ou proteína abaixo de 90 g em 2 dos 3 últimos dias, **Atenção**. ⚠️ O limite de 90 g é fixo e difere da auditoria automática, que usa 70% da meta de calorias.

---

## 11. Página do paciente

`/paciente.html?token=...`, aberta pelo comando `minha dieta`.

- Mostra a meta do dia, o consumido (calorias e macros), o cardápio prescrito e as 10 últimas refeições de hoje.
- O token vale **30 dias**. Expirado ou inválido: "link inválido"; a pessoa digita `minha dieta` de novo.
- O acesso antigo por telefone (`/api/patient/dashboard/{phone}`) está **desativado** (responde 410).
- ⚠️ A página ainda exibe a marca "LabelWise".

---

## 12. Rotas da API por nível de proteção

| Proteção | Rotas |
|---|---|
| **Cabeçalho `X-Admin-Secret`** | `/api/admin/users/*`, `/api/admin/goals/set-target`, `POST /api/nutritionist/register`, `PUT /api/nutritionist/admin/update-limit/*`, `POST /api/whatsapp/broadcast-novidade` |
| **Cabeçalho `X-Cron-Secret`** | `/api/whatsapp/send-*` (menos `send-reminder`) |
| **Cabeçalho `X-Nutri-Key`** | `/api/nutritionist/*` (menos as duas de admin acima) |
| **Token do paciente** (30 dias) | `GET /api/patient/dashboard?token=` |
| **Segredo na URL / `order_nsu`** | `POST /api/whatsapp/infinitepay-webhook[/{segredo}]` |
| **Token de verificação da Meta** | `GET /api/whatsapp/webhook` |
| ⚠️ **Sem nenhuma proteção** | `POST /api/whatsapp/send-reminder`; `/api/nutrition/*` (log-meal, meals, goals, daily-status); `/api/patient-analytics/*`; `/api/patients-management/*`; `/api/professional/*`; `/api/dashboard/*`; `/api/diet-import/parse-and-save`; `/api/smart-substitution/request`; `/api/progress-report/weekly/{userId}`. Várias expõem refeições, peso e água por telefone, e `diet-import` e `nutrition/goals` **alteram dados** |
| Aberta por natureza | `GET /api/health`, `GET /api/whatsapp/ir-para-pagamento`, `POST /api/whatsapp/webhook` (a Meta não envia segredo) |

---

## 13. Chaves e variáveis de ambiente

Lista completa no [README](../README.md#configuração). Pontos de regra:

| Variável | Se faltar |
|---|---|
| `AdminSecret` | O painel do dono responde 503. ⚠️ Mas `register` e `update-limit` aceitam `admin_master_secret_123` |
| `CronSecret` | Os crons recusam todas as chamadas. ⚠️ Mas `broadcast-novidade` passa a aceitar `senha_secreta_123` |
| `NutritionistDefaultKey` | ⚠️ Vale `nutri_secret_123` (chave mestre) |
| `MetaWhatsApp__VerifyToken` | Vale `labelwise_verify_token_123` |
| `InfinitePay__WebhookSecret` | O webhook aceita sem validação (com aviso no log) |
| `Glp1__AllowedPhones__0`, `__1`… | Ninguém usa o Modo GLP-1 |
| `Glp1__TemplateLembreteAplicacao` / `__TemplateAlertaIngestao` | Padrão `glp1_lembrete_aplicacao` e `glp1_alerta_ingestao` |
| `MetaWhatsApp__TemplateLembreteRegistro` | Padrão `lembrete_registro_refeicoes` |

---

## 14. O que NÃO existe (lacunas)

Levantadas ao ler o código. Não são defeitos escondidos; são coisas que o usuário ou o dono podem esperar e **não** encontrarão.

**Planos e cobrança**

| Lacuna | Consequência |
|---|---|
| Não há comando para **cancelar a assinatura** | A pessoa precisa falar com o suporte; o cancelamento na InfinitePay não chega ao sistema |
| Não há **cobrança recorrente** nem expiração do Premium | `Premium = true` fica para sempre depois de um pagamento, mesmo sem renovar. Só `remover parceiro` mexe nesse campo (e só para manter ou tirar) |
| Não há como o dono **remover o Premium de quem pagou** pelo painel | O painel só tira a parceria; o Premium de quem pagou só sai alterando o banco |
| Não há comando de **consulta de plano** (`meu plano`, dias restantes do teste) | O bot não diz quantos dias restam |
| Não há cobrança **B2B por paciente** | O limite da nutricionista é só um número; a cobrança é fora do sistema |

**Dados e privacidade**

| Lacuna | Consequência |
|---|---|
| Não há comando para o B2C **excluir a própria conta ou os próprios dados** | Só `glp1 reset` (dados do Modo GLP-1). Para os demais dados é preciso apagar no banco |
| A nutricionista exclui o paciente, mas **não** apaga o histórico de água, peso, conversa, teste e rastreio de pagamento | `DELETE patient` remove meta, refeições e cadastro |
| Não há ação "pausar mensagens automáticas" geral | Só o opt-out do Modo GLP-1 (`parar lembretes glp1`). Quem quer parar os lembretes de refeição e de água não tem comando |
| `glp1 reset` e `remover` não pedem confirmação | Ação imediata |

**Registro**

| Lacuna | Consequência |
|---|---|
| `remover` só alcança refeições **de hoje** | Não há como remover refeição de dia anterior pelo bot |
| Não há comando para **editar** uma refeição específica | Só o "modo correção" da **última** refeição |
| Um peso por dia | O segundo peso do mesmo dia substitui o primeiro |
| Não há comando para **desfazer** água ou peso | Só pelo banco |
| Número isolado vira remoção de refeição | Quem digita só `1` por engano remove a primeira refeição do dia |

**Operação**

| Lacuna | Consequência |
|---|---|
| Horários dos crons não estão no repositório | Precisam estar configurados no agendador externo; o GLP-1 ainda não foi agendado |
| `broadcast-novidade` não tem controle de repetição | Chamar duas vezes envia duas vezes para todos |
| Não há ação no painel para editar o limite de IA, a duração do teste ou o preço | São constantes no código (15 dias, 4 por dia, R$ 29,90) |
| Domínio do webhook de pagamento fixo no código | Ver pendência 2 do projeto |
