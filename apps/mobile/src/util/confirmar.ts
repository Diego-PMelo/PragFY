import { Alert, Platform } from 'react-native';

/** Pergunta de confirmação que funciona no celular e na web. */
export function confirmar(titulo: string, mensagem: string, botao = 'Confirmar'): Promise<boolean> {
  if (Platform.OS === 'web') {
    return Promise.resolve(globalThis.confirm?.(`${titulo}\n\n${mensagem}`) ?? false);
  }
  return new Promise((resolve) =>
    Alert.alert(titulo, mensagem, [
      { text: 'Cancelar', style: 'cancel', onPress: () => resolve(false) },
      { text: botao, style: 'destructive', onPress: () => resolve(true) },
    ]),
  );
}
