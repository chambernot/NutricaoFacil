# Pagamento da assinatura (InfinitePay)

O Nutrição Fácil cobra a assinatura por **link de checkout da InfinitePay**, gerado na hora pelo bot do WhatsApp (R$ 29,90). O Premium só é liberado quando a InfinitePay confirma o pagamento pelo webhook. Não há PicPay.

Código: `src/NutricaoFacil.Api/Controllers/WhatsAppController.cs`. Um serviço da Getnet (`src/NutricaoFacil.Infrastructure/Services/GetnetService.cs`) existe, mas não é registrado nem chamado.

## Fluxo

1. O usuário manda "assinar", "pagar", "plano" ou "assinatura".
2. A API cria um `order_nsu` (GUID) e chama `POST https://api.checkout.infinitepay.io/links` (método `GerarLinkPagamentoInfinitePayAsync`).
3. A InfinitePay devolve a URL do checkout (campo `url` ou `data.url`).
4. A API grava em `PaymentTracking` e manda ao usuário o link de rastreio `.../api/whatsapp/ir-para-pagamento?phone=<telefone>`.
5. Ao tocar no link, a API registra o clique (`Status = Clicked`) e redireciona (HTTP 302) ao checkout.
6. O usuário paga. A InfinitePay chama `POST /api/whatsapp/infinitepay-webhook/<WebhookSecret>`.
7. A API confere o segredo, grava `Premium = true` em `B2C_Trial_Users`, marca `PaymentTracking.Status = Paid` e avisa o usuário no WhatsApp.

"Já paguei" não consulta nada: só responde uma mensagem fixa pedindo para aguardar o webhook.

## Pedido de criação do link

```json
POST https://api.checkout.infinitepay.io/links
Authorization: Bearer <InfinitePay__ApiKey>

{
  "handle": "<InfinitePay__Handle>",
  "order_nsu": "<guid>",
  "items": [{ "quantity": 1, "price": 2990, "description": "Nutrição Fácil - Assinatura Mensal" }],
  "customer": { "name": "Cliente Nutrição Fácil", "phone_number": "<telefone>" },
  "webhook": { "url": "https://<domínio>/api/whatsapp/infinitepay-webhook/<WebhookSecret>", "events": ["paid"] }
}
```

No webhook, o código lê só `status` (`approved` ou `paid`), `customer.phone_number` e `order_nsu`. O webhook sempre responde 200, exceto segredo inválido (401).

## Segurança do webhook

A confirmação é aceita (`WebhookInfinitePayAutorizado`) quando: o segredo não está configurado (aceita com aviso no log); ou o segredo da URL confere (comparação de tempo constante); ou o `order_nsu` é de um link gerado pelo bot; ou existe um link antigo, criado antes da proteção, ainda não pago. Fora disso: 401.

## Dados no MongoDB

`PaymentTracking`, um documento por telefone (`_id` = telefone com DDI): `InfinitePayUrl`, `OrderNsu`, `WebhookProtegido`, `Status` (`Sent` → `Clicked` → `Paid`), `SentAt`, `ClickedAt`, `PaidAt`. `B2C_Trial_Users.Premium` guarda o acesso liberado.

## Configuração

`InfinitePay__ApiKey` e `InfinitePay__WebhookSecret` (secretos, só no Render); `InfinitePay__Handle` (InfiniteTag da conta). O valor e a descrição do item ficam fixos no código.

## Pontos de atenção

- **O domínio do webhook está fixo no código** (`labelwise-1.onrender.com`). Ao mudar de serviço ou domínio no Render, troque-o, senão as confirmações vão para o serviço antigo.
- **O Premium não expira:** um pagamento libera o acesso para sempre; não há recorrência.
- **Webhook repetido reenvia a mensagem** "Pagamento Confirmado".
- **O log grava o corpo inteiro do webhook**, com nome e telefone do pagador.
- **O link de rastreio aceita qualquer telefone** em `?phone=`.
