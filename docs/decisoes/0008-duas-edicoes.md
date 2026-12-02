# 0008 · Duas edições, Pessoal e Comercial, na mesma base de código

**Status:** aceita · 12/2026 · complementa a [0007](0007-uso-proprio-meu-pluggy.md)

## Contexto
O PragFy terá duas edições:
- **Pessoal:** para uso do dono, com o Meu Pluggy gratuito. É a que está sendo desenvolvida.
- **Comercial:** a ideia inicial, vendável e publicada nas lojas, com o plano pago da Pluggy. Fica para depois.

A Comercial não será construída agora, mas a Pessoal precisa nascer de um jeito que a Comercial reaproveite o máximo, sem reescrita.

## Decisão
1. **Uma base de código, com a edição definida por configuração.**
   - **API:** a chave `Edicao` (`Pessoal` ou `Comercial`) e feature flags (Microsoft.FeatureManagement).
   - **App:** variantes de build no `app.config.ts` (`APP_VARIANT`), e o app lê a edição e as funcionalidades em `GET /api/config`.
   - Sem fork, sem branch por edição e sem `#if`.
2. **Dados sempre por usuário.** `usuario_id` em toda tabela de dados de usuário. As consultas são filtradas pelo usuário logado (`IUsuarioAtual` e filtros globais do EF Core), mesmo com um usuário só.
3. **Diferenças atrás de interfaces.** `IOpenFinanceProvider` (Meu Pluggy × Pluggy Connect) e o fluxo de nova conexão (cadastrar `itemId` × widget). O domínio e as telas de dados não conhecem a edição.
4. **Login completo desde já.** ASP.NET Core Identity, com o cadastro aberto desligado na Pessoal.
5. **Privacidade técnica desde já.** Exportar e apagar dados por usuário, logs sem dados pessoais e campos sensíveis criptografados. A parte formal da LGPD fica para a Comercial.
6. **Custo da IA medido por usuário,** como base para precificar a Comercial.
7. **Nada da Comercial construído antes da hora.** Cobrança, painel administrativo, widget e publicação ficam para depois. A regra é só não fechar o caminho.
8. **Opcional por edição × opcional por usuário** (acrescentado em 12/2026). A edição e a configuração do servidor dizem o que **existe**: feature flags e serviços configurados, como a chave da IA, expostos em `GET /api/config`. O usuário escolhe o que **usa** entre o que existe: a IA e as notificações no celular são preferências da conta (`usuarios.ia_ativada` e `usuarios.notificacoes_ativadas`, ligadas por padrão), mudadas em `PUT /api/eu/preferencias`. A API respeita as duas camadas, não só o app: com a IA desligada pelo usuário, nenhum dado dele vai para a IA, nem pelos jobs. Uma função nova que alguns usuários podem não querer vira preferência; uma que depende do plano contratado ou da edição vira flag.

## Consequências
- **Para a Comercial ficar pronta,** basta somar uma implementação de `IOpenFinanceProvider`, telas e flags. Domínio, banco, IA e a maior parte do app ficam iguais.
- **Na Pessoal,** filtrar por usuário e manter o Identity completo custa um pouco mais do que um app de usuário único, e esse custo é aceito.
- **Testes:** cobrem as duas configurações onde houver diferença, por exemplo o cadastro desligado na Pessoal.
- **Hospedagem:** cada edição roda numa instância separada, com o mesmo código e configurações diferentes. Os dados nunca se misturam.
