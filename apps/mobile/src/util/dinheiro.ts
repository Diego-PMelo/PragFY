const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

export function formatarReais(valor: number | string | null | undefined): string {
  if (valor === null || valor === undefined || valor === '') return '—';
  return brl.format(Number(valor));
}

/**
 * Lê um valor digitado em reais ("2.350,50", "R$ 1200", "1200.5").
 * Devolve `null` para vazio e `NaN` quando não dá para entender.
 */
export function lerReais(texto: string): number | null {
  const limpo = texto.replace(/R\$|\s/g, '');
  if (limpo === '') return null;
  // Formato brasileiro: ponto separa milhar, vírgula separa centavos
  const normalizado = limpo.includes(',') ? limpo.replace(/\./g, '').replace(',', '.') : limpo;
  if (!/^\d+(\.\d{1,2})?$/.test(normalizado)) return NaN;
  return Number(normalizado);
}

/** Valor da API para o campo de texto (ex.: 2105.5 → "2105,50"). */
export function paraCampo(valor: number | string | null | undefined): string {
  if (valor === null || valor === undefined || valor === '') return '';
  return Number(valor).toFixed(2).replace('.', ',');
}

/** A soma de `valor` em cada item (a API manda os valores como número ou texto). */
export const somar = <T,>(lista: T[], valor: (item: T) => number | string) => lista.reduce((soma, item) => soma + Number(valor(item)), 0);

/** A soma dos valores das transações (ou de qualquer lista com `valor`). */
export const somarValores = (lista: { valor: number | string }[]) => somar(lista, (t) => t.valor);
