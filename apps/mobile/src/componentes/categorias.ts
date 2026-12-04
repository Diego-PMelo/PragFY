import type { Catalogo, CategoriaInfo } from '@/api/client';
import { DESTINOS, type IdDestino } from '@/tema/cores';

/** Em qual grupo fica a categoria criada pelo "+" de cada seção. */
const GRUPO_DA_SECAO: Partial<Record<IdDestino, string>> = {
  ContasDaVida: 'essencial',
  Servicos: 'servicos',
  Transacoes: 'transacoes',
  Outros: 'ajustavel',
  Dividas: 'divida',
};

/** No débito, estas seções vão para Transações (o dinheiro saiu da conta na hora); o texto diferencia as duas. */
const DO_DEBITO: Partial<Record<IdDestino, string>> = { ContasDaVida: ' · contas da vida', Outros: ' · outros' };

export type SecaoDeCategorias = {
  titulo: string;
  categorias: CategoriaInfo[];
  /** Onde o "+" cria a categoria nova; sem ele, a seção não aceita categoria nova. */
  grupoId?: string;
};

/**
 * Categorias que combinam com o sentido, em seções: entrada é receita ou transferência;
 * saída é despesa, pelos destinos do dinheiro (contas da vida, serviços, transações, outros, dívidas), ou transferência.
 * Na compra no débito, Contas da vida e Outros aparecem como "Transações · Débito": as mesmas categorias, mas o dinheiro saiu da conta na hora.
 * A API recusa o que não combina.
 */
export function secoesDaCategoria(catalogo: Catalogo, entrada: boolean, debito = false): SecaoDeCategorias[] {
  const aceita = (grupo: string | undefined) => (grupo && catalogo.gruposQueAceitamNova.includes(grupo) ? grupo : undefined);
  const porDestino = new Map<IdDestino, CategoriaInfo[]>();
  catalogo.grupos.forEach((g) => {
    const id = g.destino as IdDestino;
    porDestino.set(id, [...(porDestino.get(id) ?? []), ...g.categorias]);
  });
  const secoes: SecaoDeCategorias[] = entrada
    ? [{ titulo: 'Entrou', categorias: catalogo.receitas, grupoId: aceita('receita') }]
    : [...porDestino.entries()]
        // Na mesma ordem do card do mês
        .sort(([a], [b]) => Object.keys(DESTINOS).indexOf(a) - Object.keys(DESTINOS).indexOf(b))
        .map(([id, categorias]) => ({
          titulo: debito && DO_DEBITO[id] ? `${DESTINOS.Transacoes.nome} · Débito${DO_DEBITO[id]}` : DESTINOS[id].nome,
          categorias,
          grupoId: aceita(GRUPO_DA_SECAO[id]),
        }));
  return [...secoes, { titulo: 'Entre suas contas (não é gasto nem renda)', categorias: catalogo.transferencias }];
}
