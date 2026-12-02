import { useFonts } from '@expo-google-fonts/inter';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';

import { useSessao } from '@/sessao/sessao';
import { useCores, useEscuro, useTema } from '@/tema/cores';
import { FontesInter } from '@/tema/tipografia';

// A splash fica na tela até a fonte carregar, para o texto não "pular" de fonte
SplashScreen.preventAutoHideAsync().catch(() => undefined);

export default function RootLayout() {
  const [queryClient] = useState(() => new QueryClient({ defaultOptions: { queries: { retry: 1 } } }));
  const cores = useCores();
  const escuro = useEscuro();
  const carregarSessao = useSessao((s) => s.carregar);
  const carregarTema = useTema((s) => s.carregar);
  const [fontesProntas, erroFontes] = useFonts(FontesInter);

  useEffect(() => {
    carregarSessao();
    carregarTema();
  }, [carregarSessao, carregarTema]);

  useEffect(() => {
    // Se a fonte falhar, o app segue com a do sistema
    if (fontesProntas || erroFontes) SplashScreen.hideAsync().catch(() => undefined);
  }, [fontesProntas, erroFontes]);

  // Ao sair, limpa o cache para que nada do usuário anterior apareça
  useEffect(
    () =>
      useSessao.subscribe((atual, anterior) => {
        if (anterior.tokens && !atual.tokens) queryClient.clear();
      }),
    [queryClient],
  );

  if (!fontesProntas && !erroFontes) return null;

  return (
    <QueryClientProvider client={queryClient}>
      <StatusBar style={escuro ? 'light' : 'dark'} />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: cores.fundo } }} />
    </QueryClientProvider>
  );
}
