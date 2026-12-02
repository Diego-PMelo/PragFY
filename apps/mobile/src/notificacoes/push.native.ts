import { isRunningInExpoGo } from 'expo';
import Constants from 'expo-constants';
import * as Device from 'expo-device';
import * as Notifications from 'expo-notifications';
import { router, type Href } from 'expo-router';
import { useEffect } from 'react';
import { Platform } from 'react-native';

import { api } from '@/api/client';
import { useEu } from '@/api/consultas';
import { useSessao } from '@/sessao/sessao';

/** Mesmo canal que a API usa ao mandar o push (ExpoPush.Canal). Sem ele, o Android não mostra a notificação. */
const CANAL = 'default';

// Com o app aberto, o aviso também aparece no topo da tela
Notifications.setNotificationHandler({
  handleNotification: async () => ({ shouldShowBanner: true, shouldShowList: true, shouldPlaySound: true, shouldSetBadge: false }),
});

let tokenRegistrado: string | null = null;

/** Token do Expo Push deste celular, ou null se não der (emulador, permissão negada, app sem projeto EAS). */
async function obterToken(): Promise<string | null> {
  if (!Device.isDevice) return null;
  const projectId = Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId;
  if (!projectId) return null;

  // No Android 13+, o canal precisa existir antes do pedido de permissão
  if (Platform.OS === 'android')
    await Notifications.setNotificationChannelAsync(CANAL, {
      name: 'Avisos do PragFy',
      // Exportado por "export *" no pacote, que o plugin de lint não segue (o tsc confere o tipo)
      // eslint-disable-next-line import/namespace
      importance: Notifications.AndroidImportance.HIGH,
    });

  let { status } = await Notifications.getPermissionsAsync();
  if (status !== 'granted') ({ status } = await Notifications.requestPermissionsAsync());
  if (status !== 'granted') return null;

  return (await Notifications.getExpoPushTokenAsync({ projectId })).data;
}

async function registrar(): Promise<boolean> {
  const token = await obterToken();
  if (!token) return false;
  const { response } = await api.PUT('/api/dispositivos', { body: { token, plataforma: Platform.OS === 'ios' ? 'ios' : 'android' } });
  if (response.ok) tokenRegistrado = token;
  return response.ok;
}

/** O push só existe no app instalado (APK), num celular de verdade; no Expo Go e no emulador, não. */
export function pushDisponivel(): boolean {
  return Device.isDevice && !isRunningInExpoGo();
}

/**
 * Ao ligar as notificações na aba Conta: pede a permissão e registra este celular.
 * Devolve false se o usuário negou a permissão ou se o push não existe aqui.
 */
export async function ligarPush(): Promise<boolean> {
  if (!pushDisponivel()) return false;
  return registrar().catch(() => false);
}

/**
 * Com login: registra o celular para receber push e, quando o usuário toca num aviso,
 * abre a tela dele (o "link" que a API manda, como /classificar).
 */
export function usePush() {
  const logado = useSessao((s) => !!s.tokens);
  const resposta = Notifications.useLastNotificationResponse();
  // Desligadas na aba Conta: o celular não se registra (e a API também não manda)
  const ativadas = useEu().data?.preferencias?.notificacoesAtivadas ?? true;

  useEffect(() => {
    // No Expo Go do Android o push remoto não existe, e o expo-notifications lança erro ao tentar usá-lo.
    // No Expo Go o app roda sem push (para testar telas); o push vem no APK.
    if (!logado || ativadas !== true || isRunningInExpoGo()) return;
    // Sem push o app funciona igual: os avisos continuam no início
    registrar().catch(() => undefined);
    // O token do FCM pode mudar; aí o token do Expo é pedido e registrado de novo
    const assinatura = Notifications.addPushTokenListener(() => registrar().catch(() => undefined));
    return () => assinatura.remove();
  }, [logado, ativadas]);

  useEffect(() => {
    if (!logado || !resposta || resposta.actionIdentifier !== Notifications.DEFAULT_ACTION_IDENTIFIER) return;
    const link = resposta.notification.request.content.data?.link;
    Notifications.clearLastNotificationResponseAsync().catch(() => undefined);
    if (typeof link === 'string' && link.startsWith('/')) router.push(link as Href);
  }, [logado, resposta]);
}

/** Ao sair da conta ou desligar as notificações: este celular para de receber os avisos dela. */
export async function removerDispositivo() {
  if (!tokenRegistrado) return;
  await api.POST('/api/dispositivos/remover', { body: { token: tokenRegistrado } }).catch(() => undefined);
  tokenRegistrado = null;
}
