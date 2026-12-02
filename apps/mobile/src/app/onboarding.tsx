import { router } from 'expo-router';
import { useState } from 'react';
import { Text, View } from 'react-native';

import { Botao, Tela } from '@/componentes/ui';
import { useCores } from '@/tema/cores';

/** Os 3 slides do protótipo (prototipo/js/screens.js). */
const SLIDES = [
  {
    titulo: 'O salário acaba antes do mês?',
    texto: 'Você não está sozinho: boa parte dos brasileiros fecha o mês no vermelho ou com dívidas. O PragFy foi feito para essa realidade.',
  },
  {
    titulo: 'Conecte seus bancos com o Open Finance',
    texto: 'Seus gastos e receitas entram sozinhos e já categorizados. O que a IA não reconhecer, ela pergunta para você.',
  },
  {
    titulo: 'Um plano para a sua fase',
    texto: 'Sair das dívidas, criar um colchão ou investir: a IA entende a sua situação, mostra onde dá para economizar e monta o próximo passo.',
  },
];

export default function Onboarding() {
  const cores = useCores();
  const [i, setI] = useState(0);
  const ultimo = i === SLIDES.length - 1;

  return (
    <Tela
      rodape={
        <>
          <Botao
            titulo={ultimo ? 'Começar o diagnóstico' : 'Próximo'}
            onPress={() => (ultimo ? router.replace('/diagnostico') : setI(i + 1))}
          />
          {!ultimo ? <Botao titulo="Pular" tipo="secundario" onPress={() => router.replace('/diagnostico')} /> : null}
        </>
      }>
      <View style={{ flex: 1, justifyContent: 'center', gap: 16, paddingVertical: 40 }}>
        <View style={{ flexDirection: 'row', gap: 6 }}>
          {SLIDES.map((_, n) => (
            <View
              key={n}
              style={{ width: n === i ? 22 : 8, height: 8, borderRadius: 4, backgroundColor: n === i ? cores.destaque : cores.elevado }}
            />
          ))}
        </View>
        <Text style={{ fontSize: 28, fontWeight: '800', color: cores.texto }}>{SLIDES[i].titulo}</Text>
        <Text style={{ fontSize: 16, lineHeight: 24, color: cores.texto2 }}>{SLIDES[i].texto}</Text>
      </View>
    </Tela>
  );
}
