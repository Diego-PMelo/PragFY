import { Fragment, type ReactNode } from 'react';
import {
  ActivityIndicator,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type PressableProps,
  type StyleProp,
  type TextInputProps,
  type ViewStyle,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { RAIO, useCores, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

/** Tela com rolagem, margens e largura máxima (para a versão web). */
export function Tela({ children, rodape }: { children: ReactNode; rodape?: ReactNode }) {
  const s = estilos(useCores());
  return (
    <SafeAreaView style={s.tela}>
      <ScrollView contentContainerStyle={s.conteudo} keyboardShouldPersistTaps="handled">
        {children}
      </ScrollView>
      {rodape ? <View style={s.rodape}>{rodape}</View> : null}
    </SafeAreaView>
  );
}

/**
 * Uma área que só vira botão com `onPress`: sem ele fica parada, sem papel de botão para o leitor de tela.
 * Pressionada, ganha o estilo `pressionado` (por padrão, um pouco transparente).
 */
export function Tocavel({
  onPress,
  style,
  pressionado = { opacity: 0.85 },
  ...props
}: Omit<PressableProps, 'style'> & { style?: StyleProp<ViewStyle>; pressionado?: ViewStyle }) {
  return (
    <Pressable
      {...props}
      accessibilityRole={onPress ? 'button' : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [style, pressed ? pressionado : null]}
    />
  );
}

export function Carregando({ texto }: { texto?: string }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <SafeAreaView style={[s.tela, s.centro]}>
      <ActivityIndicator color={cores.destaque} size="large" />
      {texto ? <Text style={[s.texto2, { marginTop: 12 }]}>{texto}</Text> : null}
    </SafeAreaView>
  );
}

export function Titulo({ children, sub }: { children: ReactNode; sub?: ReactNode }) {
  const s = estilos(useCores());
  return (
    <View style={{ gap: 6, marginBottom: 8 }}>
      <Text style={s.titulo}>{children}</Text>
      {sub ? <Text style={s.texto2}>{sub}</Text> : null}
    </View>
  );
}

export function Cartao({ children, cor }: { children: ReactNode; cor?: string }) {
  const s = estilos(useCores());
  return <View style={[s.cartao, cor ? { borderLeftColor: cor, borderLeftWidth: 4 } : null]}>{children}</View>;
}

/**
 * Uma lista agrupada: o título e o total em cima e as linhas num cartão só, separadas por um fio
 * (Extrato, dívidas do Início, ordem de pagamento do Plano). `recuo` alinha o fio com o texto, depois do ícone.
 */
export function Grupo({
  titulo,
  total,
  nota,
  alerta = false,
  recuo = 64,
  children,
}: {
  titulo?: string;
  total?: ReactNode;
  nota?: ReactNode;
  alerta?: boolean;
  recuo?: number;
  children: ReactNode;
}) {
  const c = useCores();
  const linhas = (Array.isArray(children) ? children.flat() : [children]).filter(Boolean);
  return (
    <View style={{ gap: 8, marginTop: 6 }}>
      {titulo ? (
        <View style={{ flexDirection: 'row', alignItems: 'baseline', gap: 8, paddingHorizontal: 4 }}>
          <Text style={[fonte('700'), { flex: 1, color: alerta ? c.ambar : c.texto2, fontSize: 12, letterSpacing: 0.6, textTransform: 'uppercase' }]} numberOfLines={1}>
            {titulo}
          </Text>
          {typeof total === 'string' ? <Text style={[fonte('600'), { color: c.apagado, fontSize: 12.5 }]}>{total}</Text> : total}
        </View>
      ) : null}
      {nota ? <Text style={[fonte(), { color: c.apagado, fontSize: 13, lineHeight: 18, paddingHorizontal: 4 }]}>{nota}</Text> : null}
      {linhas.length > 0 ? (
        <View style={{ backgroundColor: c.cartao, borderColor: c.borda, borderWidth: 1, borderRadius: RAIO, overflow: 'hidden', boxShadow: c.sombra }}>
          {linhas.map((linha, i) => (
            <Fragment key={i}>
              {i > 0 ? <View style={{ height: 1, backgroundColor: c.borda, marginLeft: recuo }} /> : null}
              {linha}
            </Fragment>
          ))}
        </View>
      ) : null}
    </View>
  );
}

export function Texto({ children, fraco }: { children: ReactNode; fraco?: boolean }) {
  const s = estilos(useCores());
  return <Text style={fraco ? s.texto2 : s.texto}>{children}</Text>;
}

export function Botao({
  titulo,
  onPress,
  tipo = 'principal',
  carregando,
  desativado,
}: {
  titulo: string;
  onPress: () => void;
  tipo?: 'principal' | 'secundario' | 'suave';
  carregando?: boolean;
  desativado?: boolean;
}) {
  const cores = useCores();
  const s = estilos(cores);
  const inativo = desativado || carregando;
  return (
    <Pressable
      accessibilityRole="button"
      onPress={onPress}
      disabled={inativo}
      style={({ pressed }) => [
        s.botao,
        tipo === 'secundario' ? s.botaoSecundario : tipo === 'suave' ? s.botaoSuave : null,
        inativo ? { opacity: 0.5 } : null,
        pressed ? { opacity: 0.8 } : null,
      ]}>
      {carregando ? (
        <ActivityIndicator color={tipo === 'principal' ? '#fff' : cores.link} />
      ) : (
        <Text style={[s.botaoTexto, tipo === 'secundario' ? { color: cores.texto } : tipo === 'suave' ? { color: cores.link } : null]}>{titulo}</Text>
      )}
    </Pressable>
  );
}

export function Campo({ rotulo, erro, ...props }: TextInputProps & { rotulo: string; erro?: string }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ gap: 6 }}>
      <Text style={s.rotulo}>{rotulo}</Text>
      <TextInput
        placeholderTextColor={cores.apagado}
        {...props}
        style={[s.input, props.multiline ? { minHeight: 140, textAlignVertical: 'top' } : null, erro ? { borderColor: cores.vermelho } : null]}
      />
      {erro ? <Text style={s.erro}>{erro}</Text> : null}
    </View>
  );
}

export function Pergunta({ children }: { children: ReactNode }) {
  const s = estilos(useCores());
  return <Text style={[s.rotulo, { marginTop: 10 }]}>{children}</Text>;
}

type OpcaoUi = { id: string; rotulo: string; detalhe?: string | null; editavel?: boolean; /** Bolinha da cor (destino) antes do rótulo. */ cor?: string };

/**
 * Chips de escolha única ou múltipla. Com `onLongPress`, segurar um chip faz outra ação (editar);
 * com `adicionar`, um chip "+" no fim (criar uma opção nova). Com `rolar`, ficam numa linha só que rola para o lado.
 * A opção com `cor` ganha uma bolinha e, marcada, o fundo suave dessa cor.
 */
export function Chips({
  opcoes,
  valor,
  onChange,
  onLongPress,
  adicionar,
  rolar = false,
}: {
  opcoes: OpcaoUi[];
  valor: string | string[];
  onChange: (v: string) => void;
  onLongPress?: (id: string) => void;
  adicionar?: { rotulo: string; onPress: () => void };
  rolar?: boolean;
}) {
  const cores = useCores();
  const s = estilos(cores);
  const marcado = (id: string) => (Array.isArray(valor) ? valor.includes(id) : valor === id);
  const chips = (
    <>
      {opcoes.map((o) => {
        const sim = marcado(o.id);
        const comCor = sim && o.cor ? { backgroundColor: `${o.cor}2e`, borderColor: o.cor } : null;
        return (
          <Pressable
            key={o.id}
            accessibilityRole="button"
            accessibilityState={{ selected: sim }}
            accessibilityHint={onLongPress && o.editavel ? 'Segure para editar ou apagar' : undefined}
            onPress={() => onChange(o.id)}
            onLongPress={onLongPress && o.editavel ? () => onLongPress(o.id) : undefined}
            style={[s.chip, o.cor ? s.chipComCor : null, sim ? (comCor ?? s.chipMarcado) : null]}>
            {o.cor ? <View style={[s.bolinha, { backgroundColor: o.cor }]} /> : null}
            <Text style={[s.chipTexto, sim ? { color: o.cor ? cores.texto : '#fff' } : null]}>{o.rotulo}</Text>
            {o.detalhe ? <Text style={[s.chipDetalhe, sim ? { color: o.cor ? cores.texto2 : '#dfe3ff' } : null]}>{o.detalhe}</Text> : null}
          </Pressable>
        );
      })}
      {adicionar ? (
        <Pressable
          accessibilityRole="button"
          accessibilityLabel={adicionar.rotulo}
          onPress={adicionar.onPress}
          hitSlop={4}
          style={[s.chip, { borderStyle: 'dashed', paddingHorizontal: 12 }]}>
          <Text style={[s.chipTexto, { color: cores.link }]}>+</Text>
        </Pressable>
      ) : null}
    </>
  );
  if (!rolar) return <View style={s.chips}>{chips}</View>;
  // Rola até a borda da tela, sem cortar o primeiro e o último chip
  return (
    <ScrollView horizontal showsHorizontalScrollIndicator={false} style={{ marginHorizontal: -20 }} contentContainerStyle={[s.chips, { flexWrap: 'nowrap', paddingHorizontal: 20 }]}>
      {chips}
    </ScrollView>
  );
}

/** Controle segmentado: uma escolha entre poucas opções, lado a lado (Tudo, Entradas, Saídas). */
export function Segmentos({ opcoes, valor, onChange }: { opcoes: { id: string; rotulo: string }[]; valor: string; onChange: (v: string) => void }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View accessibilityRole="tablist" style={s.segmentos}>
      {opcoes.map((o) => {
        const sim = o.id === valor;
        return (
          <Pressable
            key={o.id}
            accessibilityRole="tab"
            accessibilityState={{ selected: sim }}
            onPress={() => onChange(o.id)}
            style={[s.segmento, sim ? s.segmentoMarcado : null]}>
            <Text style={[s.segmentoTexto, sim ? { color: cores.texto } : null]}>{o.rotulo}</Text>
          </Pressable>
        );
      })}
    </View>
  );
}

/** Lista de opções em linhas, com detalhe abaixo do rótulo. */
export function ListaOpcoes({ opcoes, valor, onChange }: { opcoes: OpcaoUi[]; valor: string; onChange: (v: string) => void }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ gap: 8 }}>
      {opcoes.map((o) => (
        <Pressable
          key={o.id}
          accessibilityRole="radio"
          accessibilityState={{ checked: valor === o.id }}
          onPress={() => onChange(o.id)}
          style={[s.linhaOpcao, valor === o.id ? { borderColor: cores.destaque, backgroundColor: cores.elevado } : null]}>
          <View style={[s.radio, valor === o.id ? { borderColor: cores.destaque, backgroundColor: cores.destaque } : null]} />
          <View style={{ flex: 1, gap: 2 }}>
            <Text style={s.texto}>{o.rotulo}</Text>
            {o.detalhe ? <Text style={s.texto2}>{o.detalhe}</Text> : null}
          </View>
        </Pressable>
      ))}
    </View>
  );
}

export function Aviso({ children, tipo = 'erro' }: { children: ReactNode; tipo?: 'erro' | 'info' }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={[s.aviso, { borderColor: tipo === 'erro' ? cores.vermelho : cores.destaque }]}>
      <Text style={s.texto}>{children}</Text>
    </View>
  );
}

export function Progresso({ atual, total }: { atual: number; total: number }) {
  const cores = useCores();
  const s = estilos(cores);
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 10, marginBottom: 6 }}>
      <View style={s.barra}>
        <View style={[s.barraCheia, { width: `${(atual / total) * 100}%` }]} />
      </View>
      <Text style={s.texto2}>
        {atual}/{total}
      </Text>
    </View>
  );
}

const estilos = (c: Paleta) =>
  StyleSheet.create({
    tela: { flex: 1, backgroundColor: c.fundo },
    centro: { alignItems: 'center', justifyContent: 'center' },
    conteudo: { padding: 20, paddingTop: 12, gap: 14, maxWidth: 560, width: '100%', alignSelf: 'center', flexGrow: 1 },
    rodape: { padding: 20, paddingTop: 8, gap: 10, maxWidth: 560, width: '100%', alignSelf: 'center' },
    titulo: { ...fonte('800'), fontSize: 24, letterSpacing: -0.4, color: c.texto },
    texto: { ...fonte(), fontSize: 15, color: c.texto, lineHeight: 21 },
    texto2: { ...fonte(), fontSize: 14, color: c.texto2, lineHeight: 20 },
    rotulo: { ...fonte('600'), fontSize: 13, color: c.texto2 },
    erro: { ...fonte(), fontSize: 13, color: c.vermelho },
    cartao: { backgroundColor: c.cartao, borderRadius: RAIO, padding: 16, gap: 8, borderWidth: 1, borderColor: c.borda, boxShadow: c.sombra },
    input: {
      ...fonte(),
      backgroundColor: c.input,
      borderWidth: 1,
      borderColor: c.borda,
      borderRadius: 14,
      paddingHorizontal: 14,
      minHeight: 52,
      paddingVertical: 12,
      fontSize: 15,
      color: c.texto,
    },
    botao: {
      backgroundColor: c.destaqueForte,
      minHeight: 50,
      paddingHorizontal: 16,
      borderRadius: 14,
      alignItems: 'center',
      justifyContent: 'center',
    },
    botaoSecundario: { backgroundColor: 'transparent', borderWidth: 1, borderColor: c.borda, boxShadow: 'none' },
    botaoSuave: { backgroundColor: c.destaqueSuave, boxShadow: 'none' },
    botaoTexto: { ...fonte('600'), color: '#fff', fontSize: 15 },
    chips: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
    chip: { paddingVertical: 8, paddingHorizontal: 14, borderRadius: 999, borderWidth: 1, borderColor: c.borda, backgroundColor: c.cartao },
    chipMarcado: { backgroundColor: c.destaqueForte, borderColor: c.destaqueForte },
    chipComCor: { flexDirection: 'row', alignItems: 'center', gap: 7, paddingVertical: 7, paddingHorizontal: 12 },
    bolinha: { width: 8, height: 8, borderRadius: 4 },
    segmentos: { flexDirection: 'row', backgroundColor: c.input, borderRadius: 12, padding: 3, borderWidth: 1, borderColor: c.borda },
    segmento: { flex: 1, alignItems: 'center', justifyContent: 'center', paddingVertical: 8, borderRadius: 9 },
    segmentoMarcado: { backgroundColor: c.elevado, boxShadow: c.sombra },
    segmentoTexto: { ...fonte('600'), fontSize: 13.5, color: c.apagado },
    chipTexto: { ...fonte('500'), fontSize: 13, color: c.texto2 },
    chipDetalhe: { ...fonte(), fontSize: 12, color: c.apagado },
    linhaOpcao: {
      flexDirection: 'row',
      alignItems: 'center',
      gap: 12,
      padding: 14,
      borderRadius: 14,
      borderWidth: 1,
      borderColor: c.borda,
      backgroundColor: c.cartao,
    },
    radio: { width: 20, height: 20, borderRadius: 10, borderWidth: 2, borderColor: c.apagado },
    aviso: { borderWidth: 1, borderRadius: 14, padding: 14, backgroundColor: c.cartao },
    barra: { flex: 1, height: 6, borderRadius: 3, backgroundColor: c.input, overflow: 'hidden' },
    barraCheia: { height: 6, borderRadius: 3, backgroundColor: c.destaque, backgroundImage: 'linear-gradient(90deg, #3355ff, #8b5cf6)' },
  });
