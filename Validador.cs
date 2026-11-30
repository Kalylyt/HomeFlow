using System.Text;
using System.Text.RegularExpressions;

namespace HomeFlow;

// Erro encontrado durante a validacao. A analise para no primeiro erro.
// Linha == null  -> "Erro: ..."            (programa vazio, bloco nao encerrado)
// Linha == N     -> "Erro na linha N: ..."
public class ErroValidacao : Exception
{
    public int? Linha { get; }

    public ErroValidacao(int? linha, string explicacao) : base(explicacao)
    {
        Linha = linha;
    }

    public string Formatar()
    {
        return Linha == null
            ? $"Erro: {Message}."
            : $"Erro na linha {Linha}: {Message}.";
    }
}

// Registro guardado na pilha: um bloco REPETIR que ainda nao foi fechado por FIM.
public class Bloco
{
    public int Linha;      // linha onde o bloco foi aberto (REPETIR)
    public bool TemAcao;   // se o bloco ja recebeu alguma acao (direta ou em bloco interno)

    public Bloco(int linha)
    {
        Linha = linha;
        TemAcao = false;
    }
}

// Uma linha nao vazia do arquivo, com o numero ORIGINAL da linha (contando as vazias).
public record Instrucao(int Numero, string Texto);

// Um argumento esperado: a regex que ele deve seguir e a regra explicada em texto.
public record Argumento(Regex Formato, string Regra);

// Definicao de um comando: argumentos esperados (na ordem), descricao para as
// mensagens de quantidade ("um aparelho e um valor") e se e uma das 4 acoes.
public record Comando(Argumento[] Argumentos, string Descricao, bool EhAcao);

// Resultado da validacao de um arquivo, usado pelo Program.cs.
// Codigo: 0 = valido, 1 = invalido, 2 = erro de leitura.
public record Resultado(int Codigo, string Mensagem);

public static class Validador
{
    // ---------------- Expressoes regulares ----------------
    // \A = inicio do texto, \z = fim do texto: a regex precisa casar o argumento INTEIRO.
    // (Nao usamos ^ e $ porque $ aceitaria uma quebra de linha no final.)
    // Usamos [0-9] e nao \d, porque \d aceita algarismos de outros alfabetos.

    // Numero inteiro positivo: primeiro algarismo de 1 a 9 (sem zero a esquerda,
    // sem sinal), depois qualquer quantidade de algarismos 0-9 (sem ponto decimal).
    public static readonly Regex RegexNumero = new(@"\A[1-9][0-9]*\z");

    // Identificador (aparelho): primeira posicao letra maiuscula A-Z, depois
    // letras maiusculas A-Z, algarismos 0-9 ou sublinhado _.
    public static readonly Regex RegexIdentificador = new(@"\A[A-Z][A-Z0-9_]*\z");

    // ---------------- Tipos de argumento ----------------
    private static readonly Argumento Aparelho = new(RegexIdentificador,
        "aparelho deve comecar com letra maiuscula A-Z, seguida de letras maiusculas, algarismos ou _");
    private static readonly Argumento Segundos = new(RegexNumero,
        "tempo em segundos deve ser inteiro positivo, sem sinal, decimal ou zero a esquerda");
    private static readonly Argumento Valor = new(RegexNumero,
        "valor deve ser inteiro positivo, sem sinal, decimal ou zero a esquerda");
    private static readonly Argumento Quantidade = new(RegexNumero,
        "quantidade de repeticoes deve ser inteiro positivo, sem sinal, decimal ou zero a esquerda");

    // ---------------- Tabela de comandos ----------------
    // Todos os comandos validos da HomeFlow. Quantidade e formato dos argumentos
    // sao conferidos da mesma forma para todos, a partir desta tabela.
    public static readonly Dictionary<string, Comando> Comandos = new()
    {
        ["INICIAR"]  = new(new Argumento[0], "", false),
        ["ENCERRAR"] = new(new Argumento[0], "", false),
        ["LIGAR"]    = new(new[] { Aparelho }, "um aparelho", true),
        ["DESLIGAR"] = new(new[] { Aparelho }, "um aparelho", true),
        ["AJUSTAR"]  = new(new[] { Aparelho, Valor }, "um aparelho e um valor", true),
        ["AGUARDAR"] = new(new[] { Segundos }, "um tempo em segundos", true),
        ["REPETIR"]  = new(new[] { Quantidade }, "uma quantidade de repeticoes", false),
        ["FIM"]      = new(new Argumento[0], "", false),
    };

    // Le o arquivo e devolve so as linhas nao vazias, cada uma com seu numero original.
    // File.ReadAllText reconhece UTF-8 com ou sem BOM (e remove o BOM).
    // A divisao aceita \r\n, \n ou \r, igual ao editor.
    public static List<Instrucao> LerArquivo(string caminho)
    {
        string texto = File.ReadAllText(caminho, Encoding.UTF8);
        string[] linhas = Regex.Split(texto, "\r\n|\r|\n");

        var instrucoes = new List<Instrucao>();
        for (int i = 0; i < linhas.Length; i++)
        {
            // Remove espacos e tabs de indentacao (inicio e fim da linha).
            string conteudo = linhas[i].Trim(' ', '\t');
            if (conteudo.Length > 0)
                instrucoes.Add(new Instrucao(i + 1, conteudo)); // linhas comecam em 1
        }
        return instrucoes;
    }

    // Confere quantidade e formato dos argumentos de um comando.
    public static void ConferirArgumentos(int linha, string nome, Comando comando, string[] argumentos)
    {
        int esperado = comando.Argumentos.Length;

        if (esperado == 0 && argumentos.Length > 0)
            throw new ErroValidacao(linha, $"{nome} nao aceita argumentos");

        if (argumentos.Length < esperado)
            throw new ErroValidacao(linha, $"{nome} exige {comando.Descricao}");

        if (argumentos.Length > esperado)
            throw new ErroValidacao(linha,
                $"{nome} recebeu argumentos demais: exige apenas {comando.Descricao}");

        // Cada argumento precisa casar INTEIRO com a regex do seu tipo.
        for (int i = 0; i < esperado; i++)
        {
            Argumento tipo = comando.Argumentos[i];
            if (!tipo.Formato.IsMatch(argumentos[i]))
                throw new ErroValidacao(linha,
                    $"{nome}: argumento '{Escapar(argumentos[i])}' invalido, {tipo.Regra}");
        }
    }

    // Analisa as linhas em UMA passada, de cima para baixo, e para no primeiro erro.
    public static void Validar(List<Instrucao> instrucoes, bool trace)
    {
        if (instrucoes.Count == 0)
            throw new ErroValidacao(null, "programa vazio, nenhum comando encontrado");

        // Pilha dos blocos REPETIR abertos. O topo e sempre o bloco mais interno.
        // Stack<T> cresce sozinha: nao ha limite fixo de niveis de aninhamento.
        var pilha = new Stack<Bloco>();
        int totalAcoes = 0;
        bool encerrado = false;

        for (int i = 0; i < instrucoes.Count; i++)
        {
            Instrucao instrucao = instrucoes[i];
            int linha = instrucao.Numero;

            // Separa comando e argumentos por qualquer sequencia de espacos ou tabs.
            string[] partes = Regex.Split(instrucao.Texto, "[ \t]+");
            string nome = partes[0];
            string[] argumentos = partes.Skip(1).ToArray();

            // 1. Nada pode vir depois de ENCERRAR.
            if (encerrado)
                throw new ErroValidacao(linha,
                    "comando depois de ENCERRAR; ENCERRAR deve ser a ultima linha");

            // 2. A primeira linha nao vazia precisa ser INICIAR.
            if (i == 0 && nome != "INICIAR")
                throw new ErroValidacao(linha, "o programa deve comecar com INICIAR");

            // 3. INICIAR so pode aparecer na primeira linha.
            if (i > 0 && nome == "INICIAR")
                throw new ErroValidacao(linha, "INICIAR so pode aparecer uma vez, na primeira linha");

            // 4. O comando precisa existir na tabela (comentarios como "#" nao existem nela).
            if (!Comandos.TryGetValue(nome, out Comando? comando))
            {
                string dica = Comandos.ContainsKey(nome.ToUpperInvariant())
                    ? " (comandos devem estar em letras maiusculas)"
                    : "";
                throw new ErroValidacao(linha, $"comando desconhecido '{Escapar(nome)}'{dica}");
            }

            // 5. Quantidade e formato dos argumentos.
            ConferirArgumentos(linha, nome, comando, argumentos);

            // 6. Efeito do comando.
            if (comando.EhAcao)
            {
                // LIGAR, DESLIGAR, AJUSTAR, AGUARDAR: conta para o programa e para o bloco do topo.
                totalAcoes++;
                if (pilha.Count > 0)
                    pilha.Peek().TemAcao = true;
            }
            else if (nome == "REPETIR")
            {
                // Abertura de bloco: empilha o registro com a linha de abertura.
                pilha.Push(new Bloco(linha));
            }
            else if (nome == "FIM")
            {
                // Fechamento: precisa existir um bloco aberto no topo.
                if (pilha.Count == 0)
                    throw new ErroValidacao(linha, "fechamento de repeticao sem abertura");

                Bloco bloco = pilha.Pop();
                if (!bloco.TemAcao)
                    throw new ErroValidacao(bloco.Linha,
                        $"bloco de repeticao sem nenhuma acao (fechado na linha {linha})");

                // Acao dentro do bloco interno tambem conta para o bloco externo.
                if (pilha.Count > 0)
                    pilha.Peek().TemAcao = true;
            }
            else if (nome == "ENCERRAR")
            {
                // No fim do programa a pilha deve estar vazia.
                if (pilha.Count > 0)
                    throw new ErroValidacao(null,
                        $"bloco aberto na linha {pilha.Peek().Linha} nao foi encerrado");

                if (totalAcoes == 0)
                    throw new ErroValidacao(linha, "o programa precisa ter pelo menos uma acao");

                encerrado = true;
            }

            // 7. Modo --trace: mostra o comando e a pilha (da base para o topo).
            if (trace)
                Console.WriteLine($"  linha {linha,3} | {nome,-9} | pilha (linhas de abertura): {MostrarPilha(pilha)}");
        }

        // Terminou o arquivo sem ENCERRAR: erro na ultima linha nao vazia.
        if (!encerrado)
            throw new ErroValidacao(instrucoes[^1].Numero, "o programa deve terminar com ENCERRAR");
    }

    // Le e valida um arquivo, devolvendo o codigo de saida e a mensagem final.
    public static Resultado ValidarArquivo(string caminho, bool trace)
    {
        List<Instrucao> instrucoes;
        try
        {
            instrucoes = LerArquivo(caminho);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                   || ex is ArgumentException || ex is NotSupportedException)
        {
            string motivo = ex is FileNotFoundException || ex is DirectoryNotFoundException
                ? "arquivo nao encontrado: " + caminho
                : ex.Message;
            return new Resultado(2, $"Erro: nao foi possivel ler o arquivo ({Escapar(motivo)}).");
        }

        try
        {
            Validar(instrucoes, trace);
            return new Resultado(0, "Arquivo valido: todos os comandos respeitam as regras.");
        }
        catch (ErroValidacao erro)
        {
            return new Resultado(1, erro.Formatar());
        }
    }

    // Mostra a pilha como [3, 5, 8], da base para o topo.
    // (Stack<T> enumera do topo para a base, por isso o Reverse.)
    private static string MostrarPilha(Stack<Bloco> pilha)
    {
        return "[" + string.Join(", ", pilha.Reverse().Select(b => b.Linha)) + "]";
    }

    // Troca caracteres nao ASCII (ex.: c cedilha) por \uXXXX, para a saida nunca quebrar no terminal.
    public static string Escapar(string texto)
    {
        var sb = new StringBuilder();
        foreach (char c in texto)
        {
            if (c < 32 || c > 126)
                sb.Append($"\\u{(int)c:x4}");
            else
                sb.Append(c);
        }
        return sb.ToString();
    }
}
