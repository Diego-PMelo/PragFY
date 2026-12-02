import { useQuery } from '@tanstack/react-query';

import { api, type Catalogo } from './client';

export function useCategorias() {
  return useQuery({
    queryKey: ['categorias'],
    queryFn: async (): Promise<Catalogo> => {
      const { data, response } = await api.GET('/api/categorias');
      if (!response.ok || !data) {
        throw new Error(`A API respondeu ${response.status}`);
      }
      return data;
    },
  });
}
