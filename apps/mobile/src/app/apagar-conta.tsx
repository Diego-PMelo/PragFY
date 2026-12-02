import { router } from 'expo-router';
import { useState } from 'react';

import { api, errosDeValidacao } from '@/api/client';
import { Aviso, Botao, Campo, Tela, Texto, Titulo } from '@/componentes/ui';
import { useSessao } from '@/sessao/sessao';
import { confirmar } from '@/util/confirmar';

/** Apaga a conta e tudo o que o PragFy guardou dela. Pede a senha e uma confirmação. */
export default function ApagarConta() {
  const sair = useSessao((s) => s.sair);
  const [senha, setSenha] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [apagando, setApagando] = useState(false);

  const apagar = async () => {
    setErro(null);
    if (!senha) {
      setErro('Digite sua senha.');
      return;
    }
    const ok = await confirmar(
      'Apagar a conta?',
      'Os bancos conectados, as transações, o diagnóstico, o plano e as análises serão apagados. Não dá para desfazer.',
      'Apagar tudo',
    );
    if (!ok) return;

    setApagando(true);
    const { error, response } = await api.POST('/api/eu/apagar', { body: { senha } });
    setApagando(false);
    if (!response.ok) {
      setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? `Não foi possível apagar (${response.status}).`);
      return;
    }
    await sair();
    router.replace('/');
  };

  return (
    <Tela
      rodape={
        <>
          <Botao titulo="Apagar minha conta" carregando={apagando} onPress={apagar} />
          <Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />
        </>
      }>
      <Titulo sub="Tudo o que o PragFy guardou sobre você sai do banco de dados.">Apagar minha conta</Titulo>
      <Texto>
        Os bancos conectados, as transações, as regras de categoria, o diagnóstico, o plano, as sugestões e as análises da IA serão apagados.
      </Texto>
      <Texto fraco>
        As conexões continuam no seu Meu Pluggy: o PragFy só deixa de ler. Backups feitos antes pelo backup.ps1 continuam na pasta de backups.
      </Texto>
      <Campo rotulo="Sua senha" value={senha} onChangeText={setSenha} secureTextEntry autoComplete="current-password" />
      {erro ? <Aviso>{erro}</Aviso> : null}
    </Tela>
  );
}
