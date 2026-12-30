# ArkaPro.Sales.Api

Módulo **Vendas** do ArkaPro: a loja on-line de cada empresa. Produtos, variações, fotos, visual da
loja (temas e blocos), frete próprio, checkout, pedidos e conta do comprador.

- .NET 10, quatro camadas (Domain, Application, Infrastructure, Api). Banco próprio `ARKAPRO_SALES`.
  Porta 5240 local, 8080 no container.
- **100% da venda vai para o vendedor:** cada empresa é um recebedor `biz-{empresa}` no
  arkapro-payment-api, com as próprias contas (Stripe ou InfinitePay).
- **Módulo `module.sales`** no painel (desligado por padrão). Desligado: as telas respondem 403
  `module_disabled` e a loja pública sai do ar ("loja fechada").

## Quem chama

| Rota | Quem | Autenticação |
|---|---|---|
| `/api/sales/**` | App, pelo BFF | Token do Auth (RS256) + `X-Operational-Unit-Id` |
| `/api/sales/media/**` e `/media/**` | Navegador (fotos) | Nenhuma (chaves imutáveis) |
| `/api/store/**` | Servidor da loja (arkapro-store-front) | `X-Api-Key` (seção `Clients`) |
| `/internal/payments/callback` | arkapro-payment-api | `X-Arka-Signature` (HMAC com `Payment__ApiKey`) |

A loja pública envia `X-Store-Host` (endereço acessado), `X-Store-Preview` (link de pré-visualização)
e `X-Buyer-Token` (sessão do comprador).

## Fluxo do pedido

1. Checkout: preços sempre do banco, frete pela forma escolhida, número do pedido sequencial por loja.
2. Cobrança no hub de pagamentos (`biz-{empresa}`, conta padrão da empresa). Sem link, o pedido é cancelado.
3. Aviso `charge.paid` → pedido **Pago**, estoque baixado (com o módulo de estoque) e avisos:
   e-mail ao comprador, e-mail e sino ao vendedor (outbox, com novas tentativas).
4. Sem pagamento no prazo (`Sales__PaymentTtlHours`): confere no hub e cancela.
5. O vendedor muda o status no painel: Em separação → Enviado (rastreio) → Entregue, ou Cancelado.

Templates no arkapro-notification-api: `store-login-code`, `store-order-update`, `store-new-sale` (e-mail e sino).

## Rodar local

```bash
cd ArkaPro.Sales.Api
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile --urls http://localhost:5240
```

Loja de demonstração (papelaria fictícia, fotos desenhadas por código, salvas no disco local):

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile -- seed-demo [empresa] [unidade] [endereço]
```

Sem empresa, usa a empresa de demonstração `0d5e0000-0000-4000-8000-00000000a001`. Para ver a loja
no seu painel, passe o id da sua empresa e da unidade.

## Variáveis principais

| Variável | Para quê |
|---|---|
| `ConnectionStrings__arkapro_sales` | Banco ARKAPRO_SALES |
| `Sales__Secret` | Assina links de pedido e de pré-visualização (32+ caracteres) |
| `Sales__BaseDomain` / `Sales__Scheme` | Endereço das lojas: `{loja}.{BaseDomain}` |
| `Sales__CallbackBaseUrl` | Endereço interno desta API para o hub avisar pagamentos |
| `App__BaseUrl` / `App__ApiKey` | ArkaPro.Business.Api (= `Sales__InboundApiKey` de lá) |
| `Payment__BaseUrl` / `Payment__ApiKey` | Hub de pagamentos (cliente `sales`, `Merchants=biz-*`, `CanManage=true`) |
| `Notification__BaseUrl` / `Notification__ApiKey` | E-mails e sino |
| `Storage__*` | Cloudflare R2 (sem `ServiceUrl`, fotos no disco em `Storage__LocalPath`) |
| `Manager__BaseUrl` / `Manager__ApiKey` | Módulo ligado por empresa |
| `Clients__0__Name` / `Clients__0__ApiKey` | Servidor da loja pública |
