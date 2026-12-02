import { useQueryClient } from '@tanstack/react-query';
import Constants from 'expo-constants';
import { router } from 'expo-router';
import { useState, type ReactNode } from 'react';
import { Pressable, Switch, Text, View } from 'react-native';

import { api, type Eu } from '@/api/client';
import { chaves, useConfig, useEu, useIA } from '@/api/consultas';
import { QuadradoIcone, Secao, type Tom } from '@/componentes/blocos';
import { Icone, type NomeIcone } from '@/componentes/icone';
import { Aviso, Botao, Campo, Carregando, Chips, Tela, Titulo } from '@/componentes/ui';
import { ligarPush, pushDisponivel, removerDispositivo } from '@/notificacoes/push';
import { useSessao } from '@/sessao/sessao';
import { Degrades, RAIO, useCores, useTema, type Tema } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

type Preferencias = Eu['preferencias'];

/**
 * Aba Conta (configurações): perfil, funções opcionais (IA, notificações, tema), bancos e a conta.
 * As preferências valem igual nas duas edições; a edição só decide se a IA existe no servidor.
 */
export default function Conta() {
  const cores = useCores();
  const qc = useQueryClient();
  const eu = useEu();
  const config = useConfig();
  const ia = useIA();
  const sair = useSessao((s) => s.sair);
  const { tema, escolher } = useTema();
  const [editandoNome, setEditandoNome] = useState(false);
  const [nome, setNome] = useState('');
  const [salvandoNome, setSalvandoNome] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);

  if (eu.isPending || config.isPending) return <Carregando />;
  if (!eu.data) return <Carregando texto="Não foi possível carregar a conta." />;

  // API antiga (sem preferências): tudo ligado, como o padrão
  const preferencias = eu.data.preferencias ?? { iaAtivada: true, notificacoesAtivadas: true };
  const pessoal = config.data?.edicao === 'Pessoal';

  /** Grava na API só o que mudou; a tela muda na hora e volta atrás se a API recusar. */
  const salvarPreferencias = async (mudanca: Partial<Preferencias>) => {
    setAviso(null);
    const anterior = qc.getQueryData<Eu>(chaves.eu);
    if (anterior) qc.setQueryData<Eu>(chaves.eu, { ...anterior, preferencias: { ...preferencias, ...anterior.preferencias, ...mudanca } });
    const { response } = await api.PUT('/api/eu/preferencias', {
      body: { iaAtivada: mudanca.iaAtivada ?? null, notificacoesAtivadas: mudanca.notificacoesAtivadas ?? null },
    });
    if (!response.ok) {
      if (anterior) qc.setQueryData(chaves.eu, anterior);
      setAviso('Não foi possível salvar. Confira a conexão e tente de novo.');
    }
  };

  const mudarNotificacoes = async (ligar: boolean) => {
    if (ligar && pushDisponivel() && !(await ligarPush())) {
      setAviso('O Android não deu permissão para notificações. Libere em Configurações › Apps › PragFy › Notificações.');
      return;
    }
    if (!ligar) await removerDispositivo();
    await salvarPreferencias({ notificacoesAtivadas: ligar });
  };

  const salvarNome = async () => {
    setSalvandoNome(true);
    const { data, response } = await api.PUT('/api/eu', { body: { nome: nome.trim() || null } });
    setSalvandoNome(false);
    if (!response.ok || !data) {
      setAviso('Não foi possível salvar o nome.');
      return;
    }
    qc.setQueryData(chaves.eu, data);
    setEditandoNome(false);
  };

  const textoIa = !ia.disponivel
    ? pessoal
      ? 'Desativada no servidor. Para ativar, coloque a chave da Claude (ANTHROPIC_API_KEY) no .env do PC e reinicie.'
      : 'Indisponível no momento.'
    : ia.ativada
      ? 'Leitura do diagnóstico, onde economizar, análises do mês e perguntas.'
      : 'Desligada: nada de IA aparece no app e nenhum dado seu vai para a IA.';

  const textoPush = pushDisponivel()
    ? 'Dinheiro para classificar e a análise do mês. Os avisos também ficam no Início.'
    : 'O push só chega no app instalado (APK). Os avisos continuam no Início.';

  const primeiroNome = eu.data.nome?.trim().split(/\s+/)[0];

  return (
    <Tela>
      <Titulo>Conta</Titulo>

      <View style={{ alignItems: 'center', gap: 6, paddingVertical: 8 }}>
        <View
          style={{
            width: 76,
            height: 76,
            borderRadius: 38,
            alignItems: 'center',
            justifyContent: 'center',
            backgroundColor: cores.destaque,
            backgroundImage: Degrades.avatar,
          }}>
          <Text style={[fonte('700'), { color: '#fff', fontSize: 30 }]}>{(primeiroNome?.[0] ?? '?').toUpperCase()}</Text>
        </View>
        <Text style={[fonte('700'), { fontSize: 20, color: cores.texto }]}>{eu.data.nome ?? 'Sem nome'}</Text>
        <Text style={[fonte(), { fontSize: 14, color: cores.apagado }]}>{eu.data.email}</Text>
        {!editandoNome ? (
          <Pressable
            accessibilityRole="button"
            hitSlop={8}
            onPress={() => {
              setNome(eu.data?.nome ?? '');
              setEditandoNome(true);
            }}>
            <Text style={[fonte('600'), { fontSize: 13, color: cores.link }]}>Editar nome</Text>
          </Pressable>
        ) : null}
      </View>

      {editandoNome ? (
        <Grupo>
          <View style={{ padding: 16, gap: 10 }}>
            <Campo rotulo="Como quer ser chamado" value={nome} onChangeText={setNome} autoFocus maxLength={100} />
            <View style={{ flexDirection: 'row', gap: 10 }}>
              <View style={{ flex: 1 }}>
                <Botao titulo="Cancelar" tipo="secundario" onPress={() => setEditandoNome(false)} />
              </View>
              <View style={{ flex: 1 }}>
                <Botao titulo="Salvar" carregando={salvandoNome} onPress={salvarNome} />
              </View>
            </View>
          </View>
        </Grupo>
      ) : null}

      {aviso ? <Aviso>{aviso}</Aviso> : null}

      <Secao titulo="Preferências" />
      <Grupo>
        <Linha
          icone="sparkles-outline"
          tom="violeta"
          titulo="Inteligência artificial"
          texto={textoIa}
          direita={
            <Interruptor
              valor={ia.ligada}
              desativado={!ia.disponivel}
              onChange={(v) => salvarPreferencias({ iaAtivada: v })}
              rotulo="Inteligência artificial"
            />
          }
        />
        <Linha
          icone="notifications-outline"
          tom="ambar"
          titulo="Notificações"
          texto={textoPush}
          direita={<Interruptor valor={preferencias.notificacoesAtivadas} onChange={mudarNotificacoes} rotulo="Notificações" />}
        />
        <Linha icone="contrast-outline" tom="azul" titulo="Tema" texto="Vale só para este aparelho." ultima>
          <Chips
            opcoes={[
              { id: 'sistema', rotulo: 'Do sistema' },
              { id: 'claro', rotulo: 'Claro' },
              { id: 'escuro', rotulo: 'Escuro' },
            ]}
            valor={tema}
            onChange={(v) => escolher(v as Tema)}
          />
        </Linha>
      </Grupo>

      <Secao titulo="Seus dados" />
      <Grupo>
        <Linha
          icone="business-outline"
          tom="azul"
          titulo="Bancos conectados"
          texto={config.data?.funcionalidades.conexaoPorWidget ? 'Conectar e atualizar bancos' : 'Pelo Item ID do Meu Pluggy'}
          onPress={() => router.push('/conexoes')}
        />
        <Linha
          icone="clipboard-outline"
          tom="verde"
          titulo="Refazer o diagnóstico"
          texto="Renda, custo de vida, dívidas e objetivos"
          onPress={() => router.push('/diagnostico')}
          ultima
        />
      </Grupo>

      <Secao titulo="Conta" />
      <Grupo>
        <Linha
          icone="log-out-outline"
          tom="azul"
          titulo="Sair"
          onPress={async () => {
            await removerDispositivo();
            await sair();
            router.replace('/');
          }}
        />
        <Linha icone="trash-outline" tom="vermelho" titulo="Apagar minha conta" texto="Apaga tudo o que o PragFy guardou" onPress={() => router.push('/apagar-conta')} ultima />
      </Grupo>

      <Text style={[fonte(), { fontSize: 12, color: cores.apagado, textAlign: 'center', marginTop: 6, marginBottom: 12 }]}>
        PragFy · Edição {config.data?.edicao ?? '—'} · versão {Constants.expoConfig?.version ?? '—'}
      </Text>
    </Tela>
  );
}

function Grupo({ children }: { children: ReactNode }) {
  const c = useCores();
  return (
    <View style={{ backgroundColor: c.cartao, borderRadius: RAIO, borderWidth: 1, borderColor: c.borda, boxShadow: c.sombra, overflow: 'hidden' }}>
      {children}
    </View>
  );
}

/** Linha de configuração: ícone, título, texto e, à direita, um interruptor ou uma seta. */
function Linha({
  icone,
  tom,
  titulo,
  texto,
  direita,
  onPress,
  ultima,
  children,
}: {
  icone: NomeIcone;
  tom: Tom;
  titulo: string;
  texto?: string;
  direita?: ReactNode;
  onPress?: () => void;
  ultima?: boolean;
  children?: ReactNode;
}) {
  const c = useCores();
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [
        { padding: 14, gap: 12 },
        ultima ? null : { borderBottomWidth: 1, borderBottomColor: c.borda },
        pressed ? { backgroundColor: c.elevado } : null,
      ]}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12 }}>
        <QuadradoIcone icone={icone} tom={tom} tamanho={38} />
        <View style={{ flex: 1, gap: 2 }}>
          <Text style={[fonte('600'), { fontSize: 15, color: c.texto }]}>{titulo}</Text>
          {texto ? <Text style={[fonte(), { fontSize: 12.5, color: c.apagado, lineHeight: 17 }]}>{texto}</Text> : null}
        </View>
        {direita ?? (onPress ? <Icone nome="chevron-forward" cor={c.apagado} tamanho={18} /> : null)}
      </View>
      {children}
    </Pressable>
  );
}

function Interruptor({ valor, onChange, desativado, rotulo }: { valor: boolean; onChange: (v: boolean) => void; desativado?: boolean; rotulo: string }) {
  const c = useCores();
  return (
    <Switch
      accessibilityLabel={rotulo}
      value={valor}
      onValueChange={onChange}
      disabled={desativado}
      trackColor={{ false: 'rgba(122, 119, 154, 0.35)', true: c.destaqueForte }}
      thumbColor={valor ? '#fff' : c.texto2}
      ios_backgroundColor="rgba(122, 119, 154, 0.35)"
    />
  );
}
