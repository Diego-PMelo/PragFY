import { Redirect } from 'expo-router';
import { Tabs } from 'expo-router/js-tabs';
import { View, type ColorValue } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { usePendentes } from '@/api/consultas';
import { useSincronizarAoAbrir } from '@/api/sincronizacao';
import { Icone, type NomeIcone } from '@/componentes/icone';
import { usePush } from '@/notificacoes/push';
import { useSessao } from '@/sessao/sessao';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

/** Barra de abas do protótipo: Início, Gastos, Plano e Conta. As outras telas abrem por cima, no Stack. */
export default function LayoutAbas() {
  const cores = useCores();
  const { tokens, carregada } = useSessao();
  const pendentes = usePendentes();
  const margens = useSafeAreaInsets();
  // Registra o celular para o push enquanto houver login (o usuário pode desligar na aba Conta)
  usePush();
  // Busca o que o banco tem de novo ao abrir o app e ao voltar para ele
  useSincronizarAoAbrir();

  if (carregada && !tokens) return <Redirect href="/" />;

  const aba = (title: string, cheio: NomeIcone, vazio: NomeIcone, ponto?: boolean) => ({
    title,
    tabBarIcon: ({ focused, color }: { focused: boolean; color: ColorValue }) => (
      <IconeAba nome={focused ? cheio : vazio} cor={color as string} ponto={ponto} />
    ),
  });

  return (
    <Tabs
      screenOptions={{
        headerShown: false,
        sceneStyle: { backgroundColor: cores.fundo },
        tabBarActiveTintColor: cores.link,
        tabBarInactiveTintColor: cores.apagado,
        // Altura própria: ícone + rótulo em Inter não cabem nos 48 px padrão; soma a área da barra de gestos do Android
        tabBarStyle: { backgroundColor: cores.cartao, borderTopColor: cores.borda, height: 62 + margens.bottom, paddingTop: 6, paddingBottom: 6 + margens.bottom },
        tabBarLabelStyle: { ...fonte('600'), fontSize: 11 },
      }}>
      <Tabs.Screen name="inicio" options={aba('Início', 'home', 'home-outline')} />
      <Tabs.Screen name="gastos" options={aba('Extrato', 'swap-horizontal', 'swap-horizontal-outline', (pendentes.data?.length ?? 0) > 0)} />
      <Tabs.Screen name="plano" options={aba('Plano', 'trail-sign', 'trail-sign-outline')} />
      <Tabs.Screen name="conta" options={aba('Conta', 'person-circle', 'person-circle-outline')} />
    </Tabs>
  );
}

function IconeAba({ nome, cor, ponto }: { nome: NomeIcone; cor: string; ponto?: boolean }) {
  const cores = useCores();
  return (
    <View>
      <Icone nome={nome} cor={cor} tamanho={22} />
      {ponto ? <View style={{ position: 'absolute', top: -1, right: -5, width: 8, height: 8, borderRadius: 4, backgroundColor: cores.vermelho }} /> : null}
    </View>
  );
}
