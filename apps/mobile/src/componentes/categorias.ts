import type { Catalogo, CategoriaInfo } from '@/api/client';
import { DESTINOS, type IdDestino } from '@/tema/cores';

/**
 * Categorias que combinam com o sentido, em seções: entrada é receita ou transferência;
 * saída é despesa, pelos destinos do dinheiro (contas da vida, serviços, transações, outros, dívidas), ou transferência.
 * A API recusa o que não combina.
 */
export function secoesDaCategoria(catalogo: Catalogo, entrada: boolean): { titulo: string; categorias: CategoriaInfo[] }[] {
  const porDestino = new Map<IdDestino, CategoriaInfo[]>();
  catalogo.grupos.forEach((g) => {
    const id = g.destino as IdDestino;
    porDestino.set(id, [...(porDestino.get(id) ?? []), ...g.categorias]);
  });
  const secoes = entrada
    ? [{ titulo: 'Entrou', categorias: catalogo.receitas }]
    : [...porDestino.entries()]
        // Na mesma ordem do card do mês
        .sort(([a], [b]) => Object.keys(DESTINOS).indexOf(a) - Object.keys(DESTINOS).indexOf(b))
        .map(([id, categorias]) => ({ titulo: DESTINOS[id].nome, categorias }));
  return [...secoes, { titulo: 'Entre suas contas (não é gasto nem renda)', categorias: catalogo.transferencias }];
}
