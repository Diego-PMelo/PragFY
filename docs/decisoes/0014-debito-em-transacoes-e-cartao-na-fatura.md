# 0014 · Débito em Transações e cartão só na fatura (regime de caixa)

**Status:** aceita · 12/2026

## Contexto
Depois da [ADR 0013](0013-servicos-online.md), o Outros ainda misturava dois jeitos de pagar:
- a compra no débito (o bar, a loja da cidade), que sai da conta na hora, como um Pix;
- a compra no cartão de crédito, que só sai da conta quando a fatura é paga.

O resumo do mês contava a compra no cartão no dia da compra e deixava o pagamento da fatura de fora, como transferência. Isso evitava contar duas vezes, mas o Saiu não batia com o dinheiro que de fato saiu da conta no mês.

O dono quer ver o dinheiro **quando ele sai da conta**:
- o débito junto com PIX e TED;
- a compra no crédito como dívida até a fatura ser paga, aparecendo na fatura com o nome do serviço (iFood, por exemplo);
- e poder criar as próprias categorias quando as do catálogo não servem.

## Decisão
1. **Regime de caixa no Entrou/Saiu.**
   - **As transações do cartão de crédito não contam no mês** (`Transacao.NoCartao`, gravado pela conta), nem o estorno no cartão.
   - **O pagamento da fatura, saindo da conta, conta no Saiu, em Dívidas.**
   - A regra fica num ponto só, `Destinos.DaTransacao`, usado pelo resumo do mês, pelo extrato e pelo mês típico do plano.
2. **Débito é um meio, como PIX e TED** (`TransferenciaEntrePessoas.Debito`).
   - **Reconhecimento:** pelo `paymentMethod` da Pluggy (DEBIT, DEBIT_CARD) ou pela descrição ("Compra no débito", "compra débito", "débito visa/elo/master", "maestro"...). O Nubank manda "OTHER", então a descrição é o que vale.
   - **A categoria continua vindo do nome do estabelecimento,** como no "VIELA BAR". O usuário corrige o que vier errado.
   - **O destino muda pelo meio:** a compra no débito das categorias de Contas da vida (mercado, farmácia, posto) e de Outros (Restaurantes, Lazer, Vestuário, Outros gastos, Apostas) vai para **Transações**, e aparece como "Débito · categoria".
   - **Fica onde estava:** o débito em Serviços (iFood pela NuPay), que já tem a própria linha por serviço.
3. **A fatura mostra o que o pagamento quitou.**
   - **Fatura paga** (`CalculoFatura.MontarPaga`, `GET /api/cartao/fatura/paga/{transacaoId}`): é o ciclo que fechou antes do pagamento, com o valor pago como total.
   - **As compras vêm agrupadas por categoria** (`ComprasPorCategoria`), tanto na paga quanto na aberta, com o nome do serviço.
   - **Entre o fechamento e o vencimento, enquanto não é paga, a fatura atual é a que fechou** (`Fechada`), porque é ela que o banco cobra no limite usado. Mostrar o ciclo aberto, quase vazio, jogava tudo em "Outros lançamentos". O que já caiu no ciclo seguinte aparece à parte (`NaProximaFatura`). Depois do pagamento (o "Pagamento recebido" no cartão) ou do vencimento, volta para a aberta.
   - No extrato, as compras do cartão ficam numa seção cinza, "No cartão · vai para a fatura".
4. **Categorias criadas pelo usuário** (`CategoriaDoUsuario`, tabela `categorias_do_usuario`).
   - **O que tem:** nome, ícone (Ionicons, "io:<nome>") e cor, criadas pelo "+" no fim de cada seção da troca de categoria.
   - **O id carrega o grupo** (`u.<grupo>.<6 letras>`). Assim, `CatalogoCategorias.Obter` resolve o tipo e o destino sem ir ao banco, e as regras do domínio (destinos, combinar com o sentido, fatura, plano) funcionam igual.
   - **Só o dono vê e usa** (filtro por usuário).
   - **Apagar** remove as regras "lembrar" e as sugestões de economia da categoria. As transações dela voltam para a classificação automática.

5. **Serviço é serviço, qualquer que seja o meio.** O nome do serviço online conhecido (`Servicos.Reconhecer`) é verificado antes do Pix e da TED nas saídas: um Pix para a Uber vai para Transporte por app, e um Pix para o iFood pelo app vai para Delivery. Isso revê a regra das ADRs [0012](0012-transacoes-pix-ted-e-emprestimo.md) e [0013](0013-servicos-online.md), em que todo Pix ia para Transações.
   - **O iFood Pago fica em Transações (PIX).** É o banco por onde restaurantes da cidade recebem, não o app.
   - **O Pix recebido de um serviço** (um reembolso da Uber, por exemplo) continua entrada, como antes.

## Consequências
- **Nos dados reais de novembro, o Saiu passa de R$ 6.156,17 para R$ 6.225,67:**
  - saem as compras no cartão (R$ 350,30);
  - entra o pagamento da fatura (R$ 419,80).
- **R$ 1.108,25 em compras no débito vão para Transações:** R$ 664,40 que estavam em Outros e R$ 443,85 que estavam em Contas da vida. Ficam em Serviços R$ 205,01.
- **Nos dados reais, 38 Pix saem de Transações (PIX) e vão para Serviços:** 34 para a Uber (R$ 584,79), 3 para a Nuuvem, que entrou em Apps e jogos (R$ 531,75), e 1 para o iFood (R$ 126,48).
- **O mês típico do plano segue a mesma regra.** Ele continua olhando as transações do cartão para separar os fixos da fatura (as assinaturas), sem somá-las no custo de vida.
- **As sugestões de economia da IA continuam olhando todas as compras,** inclusive as do cartão, porque mostram onde dá para cortar.
- **A diferença entre o valor pago e a soma dos itens aparece em "Outros lançamentos",** como na fatura aberta. No Nubank sobram cerca de R$ 93 por mês que não vêm nas transações da Pluggy.
- **As FKs de `transacoes`, `regras_categoria` e `economias_sugeridas` para `categorias` saíram,** porque um id `u.` não está no catálogo. A validação passou para o código: a categoria precisa existir no catálogo ou ser do próprio usuário.
- **A migration `DebitoECategoriasProprias` preenche `no_cartao`** nas transações que já existem, pelo tipo da conta. A sincronização reaplica as regras no histórico, então o débito antigo também muda de destino.
