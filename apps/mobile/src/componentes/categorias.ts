import type { Catalogo, CategoriaInfo } from '@/api/client';

/**
 * Categorias que combinam com o sentido, em seções: entrada é receita ou transferência;
 * saída é despesa (por grupo) ou transferência. A API recusa o que não combina.
 */
export function secoesDaCategoria(catalogo: Catalogo, entrada: boolean): { titulo: string; categorias: CategoriaInfo[] }[] {
  const secoes = entrada
    ? [{ titulo: 'Receita', categorias: catalogo.receitas }]
    : catalogo.grupos.map((g) => ({ titulo: g.nome, categorias: g.categorias }));
  return [...secoes, { titulo: 'Só mudou de lugar (não é receita nem gasto)', categorias: catalogo.transferencias }];
}
