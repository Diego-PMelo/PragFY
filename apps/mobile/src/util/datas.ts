const MESES = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'];

/** Mês atual no formato AAAA-MM (hora local do aparelho). */
export function mesAtual(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;
}

/** Soma meses a um AAAA-MM. */
export function somarMeses(mes: string, n: number): string {
  const [a, m] = mes.split('-').map(Number);
  const d = new Date(a, m - 1 + n, 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;
}

/** "2026-11" → "Novembro de 2026". */
export function nomeDoMes(mes: string): string {
  const [a, m] = mes.split('-').map(Number);
  const nome = MESES[m - 1] ?? mes;
  return `${nome[0].toUpperCase()}${nome.slice(1)} de ${a}`;
}

/** Daqui a n meses, curto: 3 → "mar/2027". */
export function mesDaqui(n: number): string {
  const d = new Date();
  d.setDate(1);
  d.setMonth(d.getMonth() + n);
  return `${MESES[d.getMonth()].slice(0, 3)}/${d.getFullYear()}`;
}

/** "2026-11-01" → "nov/26". */
export function mesCurto(data: string): string {
  const [a, m] = data.split('-').map(Number);
  return `${MESES[m - 1].slice(0, 3)}/${String(a).slice(2)}`;
}

/** Fração em porcentagem com vírgula: 0.1511 → "15,1%". */
export function porcento(fracao: number | string, casas = 1): string {
  return `${(Number(fracao) * 100).toFixed(casas).replace('.', ',')}%`;
}

/** "2026-11-21" → "21/11". */
export function diaMes(data: string): string {
  const [, m, d] = data.split('-');
  return `${d}/${m}`;
}

/** Data e hora curtas a partir de um ISO (ex.: 02/12 às 07:00). */
export function dataHora(iso: string | null | undefined): string {
  if (!iso) return 'nunca';
  const d = new Date(iso);
  return `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')} às ${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}

const DIAS = ['domingo', 'segunda-feira', 'terça-feira', 'quarta-feira', 'quinta-feira', 'sexta-feira', 'sábado'];

/** "2026-11-20" → "sexta-feira, 20 de nov." (para agrupar o extrato por dia). */
export function diaPorExtenso(data: string): string {
  const [a, m, d] = data.slice(0, 10).split('-').map(Number);
  const dia = new Date(a, m - 1, d);
  return `${DIAS[dia.getDay()]}, ${d} de ${MESES[m - 1].slice(0, 3)}.`;
}
