import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';

import { useSessao } from '@/sessao/sessao';
import { useCores } from '@/tema/cores';

export default function RootLayout() {
  const [queryClient] = useState(() => new QueryClient({ defaultOptions: { queries: { retry: 1 } } }));
  const cores = useCores();
  const carregar = useSessao((s) => s.carregar);

  useEffect(() => {
    carregar();
  }, [carregar]);

  // Ao sair, limpa o cache para que nada do usuário anterior apareça
  useEffect(
    () =>
      useSessao.subscribe((atual, anterior) => {
        if (anterior.tokens && !atual.tokens) queryClient.clear();
      }),
    [queryClient],
  );

  return (
    <QueryClientProvider client={queryClient}>
      <StatusBar style="auto" />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: cores.fundo } }} />
    </QueryClientProvider>
  );
}
