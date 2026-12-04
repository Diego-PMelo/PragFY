import type { Plano } from '@/api/client';
import { formatarReais } from '@/util/dinheiro';

/** As três fases do plano, na ordem: o nome, o ícone e o tom de cada uma. */
export const FASES = [
  { nome: 'Sair do vermelho', icone: 'help-buoy-outline', tom: 'vermelho' },
  { nome: 'Criar um colchão', icone: 'umbrella-outline', tom: 'ambar' },
  { nome: 'Fazer o dinheiro crescer', icone: 'trending-up', tom: 'verde' },
] as const;

/** Número, avanço e próximo passo da fase do plano: o Início e o Plano mostram igual. */
export function numeroDaFase(p: Plano): 1 | 2 | 3 {
  return p.fase === 'SairDoVermelho' ? 1 : p.fase === 'CriarUmColchao' ? 2 : 3;
}

/** Na fase 2, quanto da reserva já existe; nas outras, a API ainda não mede o avanço. */
export function progressoDaFase(p: Plano): number {
  if (p.fase === 'CriarUmColchao') {
    const meta = Number(p.situacao.metaReserva);
    return meta > 0 ? Number(p.situacao.reservaAtual) / meta : 0;
  }
  return p.fase === 'SairDoVermelho' ? 0.04 : 1;
}

export function proximoPasso(p: Plano): string {
  if (p.dividas) {
    return p.dividas.meses
      ? `pagar primeiro a dívida mais cara. Livre das dívidas em ~${p.dividas.meses} meses.`
      : 'renegociar a dívida mais cara: com o valor de hoje, os juros crescem mais do que você paga.';
  }
  if (p.carteira) return `investir ${formatarReais(p.carteira.aporteCarteira)} por mês.`;
  if (p.reserva) return `guardar ${formatarReais(p.reserva.guardarPorMes)} por mês na reserva.`;
  return 'abrir o plano.';
}
