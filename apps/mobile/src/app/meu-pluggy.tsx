import { useQueryClient } from '@tanstack/react-query';
import * as Clipboard from 'expo-clipboard';
import { router, useLocalSearchParams } from 'expo-router';
import * as WebBrowser from 'expo-web-browser';
import { useState } from 'react';
import { Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao } from '@/api/client';
import { useConectarMeuPluggy } from '@/api/conectarMeuPluggy';
import { chaves, useCredenciaisMeuPluggy } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { Aviso, Botao, Campo, Carregando, Cartao, Progresso, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

const MEU_PLUGGY = 'https://meu.pluggy.ai/login';
const DASHBOARD = 'https://dashboard.pluggy.ai';

type Passo = 1 | 2 | 3;

/**
 * Assistente do Meu Pluggy, em 3 passos (docs/decisoes.md #4): cada conta usa o próprio Meu Pluggy, gratuito.
 * 1. Criar o Meu Pluggy e conectar os bancos lá (a aprovação é no app de cada banco).
 * 2. Criar a chave de acesso no dashboard da Pluggy (Client ID e Client Secret da aplicação Demo).
 * 3. Ligar o Meu Pluggy ao PragFy pelo widget da Pluggy: os bancos entram sem copiar o Item ID.
 * No cadastro da conta (?cadastro=1) é o passo seguinte; depois, abre pela tela de bancos.
 */
export default function MeuPluggy() {
  const atuais = useCredenciaisMeuPluggy();
  const { cadastro, passo: passoInicial } = useLocalSearchParams<{ cadastro?: string; passo?: string }>();
  const [passo, setPasso] = useState<Passo | null>(passoInicial === '2' ? 2 : passoInicial === '3' ? 3 : null);

  if (atuais.isPending) return <Carregando />;

  const noCadastro = cadastro === '1';
  const atual: Passo = passo ?? (atuais.data?.configuradas ? 3 : 1);
  const seguir = () => (noCadastro ? router.replace('/') : router.back());

  return (
    <Tela>
      {noCadastro ? (
        <Titulo sub="O PragFy lê os seus bancos pelo Meu Pluggy, o app gratuito da Pluggy para uso pessoal.">Conecte seus bancos</Titulo>
      ) : (
        <Cabecalho voltar titulo="Conectar pelo Meu Pluggy" sub="Seus bancos entram pelo Meu Pluggy, gratuito, com a sua autorização." />
      )}
      <Progresso atual={atual} total={3} />

      {atual === 1 ? <PassoMeuPluggy onProximo={() => setPasso(2)} /> : null}
      {atual === 2 ? <PassoChave onVoltar={() => setPasso(1)} onProximo={() => setPasso(3)} /> : null}
      {atual === 3 ? <PassoConectar onTrocarChave={() => setPasso(2)} onConcluir={seguir} /> : null}

      <Botao titulo={noCadastro ? 'Fazer depois' : 'Cancelar'} tipo="suave" onPress={seguir} />
    </Tela>
  );
}

function Etapas({ titulo, itens }: { titulo: string; itens: string[] }) {
  const cores = useCores();
  return (
    <Cartao>
      <Text style={{ ...fonte('700'), fontSize: 17, color: cores.texto }}>{titulo}</Text>
      {itens.map((t, i) => (
        <View key={t} style={{ flexDirection: 'row', gap: 10 }}>
          <Text style={{ ...fonte('700'), fontSize: 15, color: cores.destaque, width: 18 }}>{i + 1}.</Text>
          <Text style={{ ...fonte(), fontSize: 15, color: cores.texto, flex: 1, lineHeight: 21 }}>{t}</Text>
        </View>
      ))}
    </Cartao>
  );
}

function PassoMeuPluggy({ onProximo }: { onProximo: () => void }) {
  return (
    <>
      <Etapas
        titulo="Crie o seu Meu Pluggy"
        itens={[
          'Entre com o seu e-mail. A Pluggy manda um código para ele: não há senha para criar.',
          'Toque em conectar uma conta e escolha o seu banco.',
          'Aprove no app do banco e volte. Repita para cada banco que quiser ver no PragFy.',
        ]}
      />
      <Texto fraco>
        O Meu Pluggy é gratuito para uso pessoal e guarda a autorização do Open Finance de cada banco. A Pluggy é regulada pelo
        Banco Central, e ninguém consegue fazer transações com essa autorização.
      </Texto>
      <Botao titulo="Abrir o Meu Pluggy" onPress={() => void WebBrowser.openBrowserAsync(MEU_PLUGGY)} />
      <Botao titulo="Já conectei meus bancos" tipo="secundario" onPress={onProximo} />
    </>
  );
}

function PassoChave({ onVoltar, onProximo }: { onVoltar: () => void; onProximo: () => void }) {
  const qc = useQueryClient();
  const atuais = useCredenciaisMeuPluggy();
  const [clientId, setClientId] = useState('');
  const [clientSecret, setClientSecret] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erros, setErros] = useState<Record<string, string[]>>({});
  const [erro, setErro] = useState<string | null>(null);

  const colar = async (definir: (v: string) => void) => definir((await Clipboard.getStringAsync()).trim());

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
    onProximo();
  };

  return (
    <>
      <Etapas
        titulo="Crie a sua chave de acesso"
        itens={[
          'No dashboard da Pluggy, toque em Registrar e use o mesmo e-mail do Meu Pluggy.',
          'A Pluggy pede um app autenticador (Google Authenticator ou Microsoft Authenticator): instale, escaneie o código da tela e digite os 6 números.',
          'Abra a aplicação "Demo", que já vem criada, e copie o Client ID e o Client Secret para cá.',
        ]}
      />
      <Texto fraco>É de graça e se faz uma vez só. Com essa chave, só o PragFy lê os bancos do seu Meu Pluggy.</Texto>
      <Botao titulo="Abrir o dashboard da Pluggy" tipo="secundario" onPress={() => void WebBrowser.openBrowserAsync(DASHBOARD)} />

      {atuais.data?.configuradas ? (
        <Aviso tipo="info">
          {`Em uso: Client ID …${atuais.data.clientIdFinal}. Preencha só para trocar (quando o secret vencer, por exemplo).`}
        </Aviso>
      ) : null}

      <Campo
        rotulo="Client ID"
        placeholder="1a2b3c4d-..."
        autoCapitalize="none"
        autoCorrect={false}
        value={clientId}
        onChangeText={setClientId}
        erro={erros.clientId?.[0]}
      />
      <Botao titulo="Colar o Client ID" tipo="suave" onPress={() => void colar(setClientId)} />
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
      <Botao titulo="Colar o Client Secret" tipo="suave" onPress={() => void colar(setClientSecret)} />
      <Texto fraco>O PragFy confere a chave na Pluggy antes de salvar. O secret fica criptografado no servidor e vale 180 dias; o app avisa antes de vencer.</Texto>

      {erro ? <Aviso>{erro}</Aviso> : null}
      <Botao titulo="Salvar e continuar" onPress={salvar} carregando={salvando} desativado={!clientId.trim() || !clientSecret.trim()} />
      {atuais.data?.configuradas ? <Botao titulo="Manter a chave atual" tipo="secundario" onPress={onProximo} /> : null}
      <Botao titulo="Voltar ao passo anterior" tipo="suave" onPress={onVoltar} />
    </>
  );
}

function PassoConectar({ onTrocarChave, onConcluir }: { onTrocarChave: () => void; onConcluir: () => void }) {
  const { conectar, conectando } = useConectarMeuPluggy();
  const [aviso, setAviso] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [conectado, setConectado] = useState(false);

  const ligar = async () => {
    setErro(null);
    setAviso(null);
    const r = await conectar();
    if (r.tipo === 'conectado') {
      setConectado(true);
      setAviso(r.mensagem);
    } else if (r.tipo === 'erro') {
      setErro(r.mensagem);
    }
  };

  return (
    <>
      <Etapas
        titulo="Ligue o Meu Pluggy ao PragFy"
        itens={[
          'Toque em "Conectar meus bancos". Abre a tela da Pluggy.',
          'Entre no Meu Pluggy com o seu e-mail e autorize o PragFy.',
          'Pronto: o app volta sozinho, com os bancos e os últimos 12 meses de transações.',
        ]}
      />
      <Texto fraco>O Meu Pluggy atualiza cada banco uma vez por dia, sozinho. Se conectar um banco novo lá depois, volte aqui e toque em conectar de novo.</Texto>
      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {erro ? <Aviso>{erro}</Aviso> : null}
      {conectado ? (
        <Botao titulo="Concluir" onPress={onConcluir} />
      ) : (
        <Botao titulo="Conectar meus bancos" onPress={ligar} carregando={conectando} />
      )}
      <Botao titulo="Trocar a chave de acesso" tipo="suave" onPress={onTrocarChave} />
    </>
  );
}
