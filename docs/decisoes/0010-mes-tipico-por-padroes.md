# 0010 · Plano pelo mês típico, não pela média simples

**Status:** aceita · 12/2026

## Contexto
Até aqui, o plano tirava a **média simples dos últimos 3 meses** de tudo o que entrou e saiu. Com dados reais, isso falhava:
- **Gastos que não são do mês:** um Pix grande e único (repassar um empréstimo, comprar um móvel) fazia o plano dizer que "falta dinheiro todo mês", quando na conta sobrava.
- **Renda que não é do mês:** o saque-aniversário do FGTS, as férias com 1/3 e o 13º inflavam a renda dos meses em que caíam.
- **A caixinha ficava fora da reserva,** embora seja exatamente o dinheiro guardado para imprevistos.

O que o usuário espera é que o PragFy entenda o **padrão**: o que se repete todo mês (salário, aluguel, escola, celular) é fixo; o resto é variável; o que foge disso fica de lado.

## Decisão
1. **O plano usa o mês típico dos últimos 6 meses completos** (`AnaliseDePadroes`, domínio puro, com testes).
   - **Fixo:** um grupo (direção + descrição normalizada, ou a pessoa no Pix) presente em pelo menos 2/3 dos meses, com no mínimo 3.
   - **Valor típico:** a média do valor "normal". Num mês acima de 1,5× a mediana, entra a mediana e o excesso fica fora do padrão.
   - **Variável:** a média dos totais do mês, com o mesmo teto.
   - **Mediana com teto, não média:** um valor atípico não puxa o mês típico, e mesmo assim nada some. O excesso aparece em "Ficou fora do mês típico".
2. **Renda extra é uma categoria** (`Categoria.Extra`: Férias, 13º salário e Saque-aniversário (FGTS); férias e 13º eram uma categoria só, "Férias e 13º", e foram separadas). Fica fora do mês típico, e o plano sugere o destino dela pela fase.
3. **O usuário corrige por transação:** "Fixo todo mês" ou "Variável" valem para o grupo (`RegraNatureza`); "Só desta vez" vale para uma transação.
4. **Reserva = poupanças + caixinhas e investimentos.**
5. **Com menos de 3 meses de histórico,** continua a média simples; sem Open Finance, o diagnóstico.

## Consequências
- **O plano fica mais próximo da conta real:** com os dados do dono, a "falta" de R$ 751 por mês virou uma sobra típica de cerca de R$ 1,6 mil.
- **Explicável:** o app mostra quais fixos entraram, em quantos meses apareceram e o que ficou de fora, e a IA recebe só categorias e valores.
- **Mais cálculo por requisição:** o perfil é montado a cada `/api/plano` e `/api/extrato` (6 meses de transações de um usuário). Se pesar, dá para guardar o perfil após cada sincronização.
- **Limites conhecidos:**
  - Um gasto novo e fixo (uma assinatura nova) só vira fixo no 3º mês. Até lá, conta como variável.
  - Empréstimos repassados a outra pessoa e devolvidos por ela ainda contam como entradas e saídas. Eles serão tratados à parte, num "acerto com a pessoa" (próximo PR).
