import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Linking, Pressable, Text } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao } from '@/api/client';
import { chaves, useCredenciaisMeuPluggy } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { Aviso, Botao, Campo, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

const DASHBOARD = 'https://dashboard.pluggy.ai';

/**
 * As credenciais do Meu Pluggy desta conta (Client ID e Client Secret da aplicação no dashboard.pluggy.ai).
 * Cada conta lê só os bancos que conectou no próprio Meu Pluggy. No cadastro, é o segundo passo.
 */
export default function MeuPluggy() {
  const cores = useCores();
  const qc = useQueryClient();
  const { cadastro } = useLocalSearchParams<{ cadastro?: string }>();
  const noCadastro = cadastro === '1';
  const atuais = useCredenciaisMeuPluggy();
  const [clientId, setClientId] = useState('');
  const [clientSecret, setClientSecret] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erros, setErros] = useState<Record<string, string[]>>({});
  const [erro, setErro] = useState<string | null>(null);

  if (atuais.isPending) return <Carregando />;

  const seguir = () => (noCadastro ? router.replace('/') : router.back());

  const salvar = async () => {
    if (salvando) return;
    setSalvando(true);
    setErros({});
    setErro(null);
    const { data, error, response } = await api.PUT('/api/eu/meu-pluggy', { body: { clientId: clientId.trim(), clientSecret: clientSecret.trim() } });
    setSalvando(false);
    if (!response.ok || !data) {
      const porCampo = errosDeValidacao(error);
      setErros(porCampo);
      setErro(Object.keys(porCampo).length > 0 ? null : (detalheDoProblema(error) ?? `Não foi possível salvar (${response.status}).`));
      return;
    }
    await qc.invalidateQueries({ queryKey: chaves.meuPluggy });
    await qc.invalidateQueries({ queryKey: chaves.config });
    seguir();
  };

  const instrucoes = (
    <Cartao>
      <Text style={{ ...fonte('700'), fontSize: 16, color: cores.texto }}>Onde encontrar</Text>
      <Texto fraco>
        1. Crie a sua conta no meu.pluggy.ai e conecte os seus bancos pelo Open Finance.{'\n'}
        2. No dashboard da Pluggy, crie uma aplicação (é gratuita para uso pessoal).{'\n'}
        3. Copie o Client ID e o Client Secret dela e cole aqui. O secret aparece uma vez só e vale 180 dias.
      </Texto>
      <Pressable accessibilityRole="link" onPress={() => Linking.openURL(DASHBOARD)} style={{ paddingVertical: 4 }}>
        <Text style={{ ...fonte('600'), color: cores.destaque, fontSize: 15 }}>Abrir o dashboard.pluggy.ai</Text>
      </Pressable>
    </Cartao>
  );

  return (
    <Tela>
      {noCadastro ? (
        <Titulo sub="Passo 2 de 2. O PragFy lê os seus bancos pelo seu Meu Pluggy, com as credenciais da sua aplicação na Pluggy.">
          Seu Meu Pluggy
        </Titulo>
      ) : (
        <Cabecalho voltar titulo="Credenciais do Meu Pluggy" sub="O PragFy lê os seus bancos pelo seu Meu Pluggy." />
      )}

      {atuais.data?.configuradas ? (
        <Aviso tipo="info">
          {atuais.data.origem === 'servidor'
            ? `Em uso: as credenciais do servidor (Client ID …${atuais.data.clientIdFinal}). Cadastre as suas para trocar.`
            : `Em uso: Client ID …${atuais.data.clientIdFinal}. Cadastre de novo para trocar (quando o secret vencer, por exemplo).`}
        </Aviso>
      ) : null}

      {instrucoes}

      <Campo
        rotulo="Client ID"
        placeholder="1a2b3c4d-..."
        autoCapitalize="none"
        autoCorrect={false}
        value={clientId}
        onChangeText={setClientId}
        erro={erros.clientId?.[0]}
      />
      <Campo
        rotulo="Client Secret"
        placeholder="Cole o secret"
        autoCapitalize="none"
        autoCorrect={false}
        secureTextEntry
        value={clientSecret}
        onChangeText={setClientSecret}
        erro={erros.clientSecret?.[0]}
      />
      <Texto fraco>O PragFy confere as credenciais na Pluggy antes de salvar. O secret fica guardado criptografado no servidor e nunca volta para o app.</Texto>

      {erro ? <Aviso>{erro}</Aviso> : null}
      <Botao titulo="Salvar e continuar" onPress={salvar} carregando={salvando} desativado={!clientId.trim() || !clientSecret.trim()} />
      <Botao titulo={noCadastro ? 'Fazer depois' : 'Cancelar'} tipo="secundario" onPress={seguir} />
    </Tela>
  );
}
