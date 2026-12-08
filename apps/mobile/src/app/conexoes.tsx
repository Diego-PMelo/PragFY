import { useQueryClient } from '@tanstack/react-query';
import * as Linking from 'expo-linking';
import { router } from 'expo-router';
import * as WebBrowser from 'expo-web-browser';
import { useEffect, useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao, type Conexao } from '@/api/client';
import { recarregarDadosBancarios, useConexoes, useConfig, useCredenciaisMeuPluggy, useEu } from '@/api/consultas';
import { Cabecalho } from '@/componentes/blocos';
import { Aviso, Botao, Campo, Carregando, Cartao, Tela, Texto } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { confirmar } from '@/util/confirmar';
import { dataHora } from '@/util/datas';
import { contagem } from '@/util/texto';

/** Por quanto tempo a tela fica conferindo se o banco recém-conectado já mandou os dados. */
const ESPERA_DOS_DADOS_MS = 3 * 60_000;
const INTERVALO_DA_ESPERA_MS = 15_000;

/** Comercial: os bancos entram pelo widget da Belvo dentro do app. Pessoal: pelo itemId do Meu Pluggy. */
export default function Conexoes() {
  const config = useConfig();
  if (config.isPending) return <Carregando />;
  return config.data?.funcionalidades.conexaoPorWidget ? (
    <ConexoesPorWidget portal={config.data.urlPortalConsentimentos ?? null} />
  ) : (
    <ConexoesMeuPluggy />
  );
}

/** Um banco conectado: contas, última sincronização, avisos e as ações. */
function CartaoDaConexao({
  c,
  sincronizando,
  carregandoDados,
  dicaAutorizacao,
  onSincronizar,
  onRemover,
}: {
  c: Conexao;
  sincronizando: boolean;
  carregandoDados?: boolean;
  dicaAutorizacao: string;
  onSincronizar: () => void;
  onRemover: () => void;
}) {
  const cores = useCores();
  return (
    <Cartao cor={c.corBanco ? `#${c.corBanco.replace('#', '')}` : cores.destaque}>
      <Text style={{ ...fonte(), fontSize: 17, ...fonte('700'), color: cores.texto }}>{c.banco}</Text>
      <Texto fraco>
        {carregandoDados
          ? 'Recebendo os dados do banco. Isso pode levar alguns minutos.'
          : `${contagem(Number(c.contas), 'conta', 'contas')} · sincronizado ${dataHora(c.sincronizadoEm)}`}
      </Texto>
      {c.autorizacaoExpiraEm ? (
        <Text style={{ ...fonte(), color: c.autorizacaoVencendo ? cores.ambar : cores.texto2, fontSize: 14 }}>
          Autorização até {new Date(c.autorizacaoExpiraEm).toLocaleDateString('pt-BR')}
          {c.autorizacaoVencendo ? ` · ${dicaAutorizacao}` : ''}
        </Text>
      ) : null}
      {c.erro ? <Text style={{ ...fonte(), color: cores.vermelho, fontSize: 14 }}>{c.erro}</Text> : null}
      <View style={{ flexDirection: 'row', gap: 10, marginTop: 6 }}>
        <View style={{ flex: 1 }}>
          <Botao titulo="Sincronizar agora" tipo="secundario" carregando={sincronizando} onPress={onSincronizar} />
        </View>
        <View style={{ flex: 1 }}>
          <Botao titulo="Remover" tipo="secundario" onPress={onRemover} />
        </View>
      </View>
    </Cartao>
  );
}

/**
 * Edição Comercial: o usuário informa o CPF, escolhe o banco no widget da Belvo, aprova no app do banco e volta.
 * O CPF vai só para a Belvo (o PragFy não guarda). Depois, a Belvo avisa a API por webhook quando há dados novos.
 */
function ConexoesPorWidget({ portal }: { portal: string | null }) {
  const cores = useCores();
  const eu = useEu();
  const conexoes = useConexoes();
  const qc = useQueryClient();
  const [cpf, setCpf] = useState('');
  const [nome, setNome] = useState<string | null>(null);
  const [errosCampos, setErrosCampos] = useState<Record<string, string>>({});
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState<string | null>(null);
  const [esperarAte, setEsperarAte] = useState(0);

  const nomeDoTitular = (nome ?? eu.data?.nome ?? '').trim();
  const semDados = (conexoes.data ?? []).filter((c) => Number(c.contas) === 0 && !c.erro);

  const concluir = async () => {
    const { data, error, response } = await api.POST('/api/conexoes/belvo/concluir');
    if (!response.ok || !data) {
      setErro(detalheDoProblema(error) ?? `Não foi possível concluir a conexão (${response.status}).`);
      return;
    }
    if (data.novas.length > 0) {
      setCpf('');
      setEsperarAte(Date.now() + ESPERA_DOS_DADOS_MS);
      setAviso(`${data.novas.map((n) => n.banco).join(', ')} conectado. Os dados chegam em instantes.`);
    } else {
      setAviso('Nenhum banco novo por aqui ainda. Se você aprovou no app do banco, ele aparece nesta tela em alguns minutos.');
    }
    await recarregarDadosBancarios(qc);
  };

  // Enquanto o banco recém-conectado não manda os dados, a tela confere de tempos em tempos
  useEffect(() => {
    if (semDados.length === 0 || Date.now() > esperarAte) return;
    const t = setTimeout(async () => {
      await Promise.all(semDados.map((c) => api.POST('/api/conexoes/{id}/sincronizar', { params: { path: { id: c.id } } })));
      await recarregarDadosBancarios(qc);
    }, INTERVALO_DA_ESPERA_MS);
    return () => clearTimeout(t);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [conexoes.dataUpdatedAt, esperarAte]);

  if (conexoes.isPending || eu.isPending) return <Carregando />;

  const conectar = async () => {
    setErro(null);
    setAviso(null);
    setErrosCampos({});
    setOcupado('novo');
    try {
      const retorno = Linking.createURL('conexao-belvo');
      const { data, error, response } = await api.POST('/api/conexoes/widget', {
        body: { cpf, nome: nomeDoTitular || null, retorno },
      });
      if (!response.ok || !data) {
        const campos = Object.fromEntries(Object.entries(errosDeValidacao(error)).map(([campo, msgs]) => [campo, msgs[0]]));
        setErrosCampos(campos);
        if (Object.keys(campos).length === 0) setErro(detalheDoProblema(error) ?? `Não foi possível abrir a conexão (${response.status}).`);
        return;
      }
      // Abre o widget; ele volta para o app pelo endereço de retorno (ou o usuário fecha)
      await WebBrowser.openAuthSessionAsync(data.url, retorno);
      await concluir();
    } finally {
      setOcupado(null);
    }
  };

  const sincronizar = async (c: Conexao) => {
    setErro(null);
    setAviso(null);
    setOcupado(c.id);
    const { data, error, response } = await api.POST('/api/conexoes/{id}/sincronizar', { params: { path: { id: c.id } } });
    setOcupado(null);
    if (!response.ok || !data) setErro(detalheDoProblema(error) ?? `Não foi possível sincronizar (${response.status}).`);
    else setAviso(`${c.banco}: ${data.transacoesNovas} transações novas.`);
    await recarregarDadosBancarios(qc);
  };

  const remover = async (c: Conexao) => {
    const ok = await confirmar(
      `Remover ${c.banco}?`,
      'O consentimento no banco é revogado, e as contas, transações e dívidas que vieram dele são apagadas do PragFy.',
      'Remover',
    );
    if (!ok) return;
    await api.DELETE('/api/conexoes/{id}', { params: { path: { id: c.id } } });
    await recarregarDadosBancarios(qc);
  };

  return (
    <Tela>
      <Cabecalho voltar titulo="Bancos conectados" sub="Pelo Open Finance: você autoriza no app do seu banco e pode revogar quando quiser." />

      {conexoes.data?.length === 0 ? <Texto fraco>Nenhum banco conectado ainda.</Texto> : null}
      {conexoes.data?.map((c) => (
        <CartaoDaConexao
          key={c.id}
          c={c}
          sincronizando={ocupado === c.id}
          carregandoDados={Number(c.contas) === 0 && !c.erro}
          dicaAutorizacao="conecte o banco de novo para renovar"
          onSincronizar={() => sincronizar(c)}
          onRemover={() => remover(c)}
        />
      ))}

      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {erro ? <Aviso>{erro}</Aviso> : null}

      <Cartao>
        <Text style={{ ...fonte(), fontSize: 16, ...fonte('700'), color: cores.texto }}>Conectar um banco</Text>
        <Texto fraco>
          Informe o CPF do titular das contas, escolha o banco e aprove no app dele. O CPF vai só para a Belvo, a empresa
          autorizada que faz a conexão; o PragFy não guarda.
        </Texto>
        <Texto fraco>Se a lista de bancos vier vazia, digite o nome do seu banco na busca.</Texto>
        <Campo
          rotulo="CPF do titular"
          placeholder="000.000.000-00"
          keyboardType="number-pad"
          autoComplete="off"
          maxLength={14}
          value={cpf}
          onChangeText={setCpf}
          erro={errosCampos.cpf}
        />
        <Campo
          rotulo="Nome do titular"
          placeholder="Como está no banco"
          autoCapitalize="words"
          value={nome ?? eu.data?.nome ?? ''}
          onChangeText={setNome}
          erro={errosCampos.nome}
        />
        {errosCampos.retorno ? <Aviso>{errosCampos.retorno}</Aviso> : null}
        <Botao titulo="Escolher o banco" onPress={conectar} carregando={ocupado === 'novo'} desativado={!cpf.trim() || !nomeDoTitular} />
        <Texto fraco>
          A primeira carga traz até 12 meses de transações. Depois, o banco avisa o PragFy quando há movimentações novas, e elas
          aparecem sem você precisar fazer nada.
        </Texto>
      </Cartao>

      {portal ? (
        <Pressable accessibilityRole="link" onPress={() => WebBrowser.openBrowserAsync(portal)} style={{ paddingVertical: 4 }}>
          <Text style={{ ...fonte('600'), color: cores.link, fontSize: 15 }}>Gerenciar consentimentos do Open Finance</Text>
        </Pressable>
      ) : null}
    </Tela>
  );
}

/** Edição Pessoal: os bancos são conectados no Meu Pluggy e o app só cadastra o itemId. */
function ConexoesMeuPluggy() {
  const cores = useCores();
  const credenciais = useCredenciaisMeuPluggy();
  const conexoes = useConexoes();
  const qc = useQueryClient();
  const [itemId, setItemId] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState<string | null>(null);

  if (credenciais.isPending || conexoes.isPending) return <Carregando />;
  const comCredenciais = !!credenciais.data?.configuradas;

  const conectar = async () => {
    setErro(null);
    setAviso(null);
    setOcupado('novo');
    const { data, error, response } = await api.POST('/api/conexoes', { body: { itemId: itemId.trim() } });
    setOcupado(null);
    if (!response.ok || !data) {
      const campos = Object.values(errosDeValidacao(error)).flat();
      setErro(campos[0] ?? detalheDoProblema(error) ?? `Não foi possível conectar (${response.status}).`);
      return;
    }
    setItemId('');
    setAviso(`${data.conexao.banco} conectado: ${data.transacoesNovas} transações, ${data.pendentes} para classificar.`);
    await recarregarDadosBancarios(qc);
  };

  const sincronizar = async (c: Conexao) => {
    setErro(null);
    setAviso(null);
    setOcupado(c.id);
    const { data, error, response } = await api.POST('/api/conexoes/{id}/sincronizar', { params: { path: { id: c.id } } });
    setOcupado(null);
    if (!response.ok || !data) {
      setErro(detalheDoProblema(error) ?? `Não foi possível sincronizar (${response.status}).`);
    } else {
      setAviso(`${c.banco}: ${data.transacoesNovas} transações novas.`);
    }
    await recarregarDadosBancarios(qc);
  };

  const remover = async (c: Conexao) => {
    const ok = await confirmar(`Remover ${c.banco}?`, 'As contas, transações e dívidas que vieram deste banco serão apagadas do PragFy.', 'Remover');
    if (!ok) return;
    await api.DELETE('/api/conexoes/{id}', { params: { path: { id: c.id } } });
    await recarregarDadosBancarios(qc);
  };

  return (
    <Tela>
      <Cabecalho voltar titulo="Bancos conectados" sub="Seus bancos entram pelo Meu Pluggy, o app gratuito da Pluggy para uso pessoal." />

      <Cartao>
        <Text style={{ ...fonte(), fontSize: 16, ...fonte('700'), color: cores.texto }}>Seu Meu Pluggy</Text>
        {comCredenciais ? (
          <Texto fraco>
            {credenciais.data?.origem === 'servidor'
              ? `Usando as credenciais do servidor (Client ID …${credenciais.data.clientIdFinal}).`
              : `Client ID …${credenciais.data?.clientIdFinal}. O secret fica criptografado no servidor.`}
          </Texto>
        ) : (
          <Aviso>Cadastre o Client ID e o Client Secret do seu Meu Pluggy para conectar os seus bancos.</Aviso>
        )}
        <Botao
          titulo={comCredenciais ? 'Trocar credenciais' : 'Cadastrar credenciais'}
          tipo={comCredenciais ? 'secundario' : 'principal'}
          onPress={() => router.push('/meu-pluggy')}
        />
      </Cartao>

      {conexoes.data?.length === 0 ? <Texto fraco>Nenhum banco conectado ainda.</Texto> : null}
      {conexoes.data?.map((c) => (
        <CartaoDaConexao
          key={c.id}
          c={c}
          sincronizando={ocupado === c.id}
          dicaAutorizacao="renove no Dashboard da Pluggy"
          onSincronizar={() => sincronizar(c)}
          onRemover={() => remover(c)}
        />
      ))}

      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {erro ? <Aviso>{erro}</Aviso> : null}

      <Cartao>
        <Text style={{ ...fonte(), fontSize: 16, ...fonte('700'), color: cores.texto }}>Conectar um banco</Text>
        <Texto fraco>
          1. No meu.pluggy.ai, conecte o banco pelo Open Finance.{'\n'}
          2. No Dashboard da Pluggy, na página Demo da sua aplicação, clique em &quot;Connect Account&quot; → MeuPluggy.{'\n'}
          3. Em &quot;Connected Items&quot;, copie o Item ID do banco e cole aqui.
        </Texto>
        <Campo
          rotulo="Item ID"
          placeholder="1a2b3c4d-..."
          autoCapitalize="none"
          autoCorrect={false}
          value={itemId}
          onChangeText={setItemId}
        />
        <Botao
          titulo="Conectar"
          onPress={conectar}
          carregando={ocupado === 'novo'}
          desativado={!itemId.trim() || !comCredenciais}
        />
        <Texto fraco>A primeira sincronização traz até 12 meses de transações. Depois, o PragFy busca o que há de novo toda vez que você abre o app (e todo dia às 7h). O Meu Pluggy atualiza cada banco a cada 24 horas: o que acabou de acontecer pode levar até um dia para aparecer.</Texto>
      </Cartao>
    </Tela>
  );
}
