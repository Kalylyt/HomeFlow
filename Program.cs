using HomeFlow;

// Linha de comando do validador HomeFlow.
//   homeflow arquivo.txt            valida um arquivo
//   homeflow arquivo.txt --trace    mostra a pilha a cada linha
//   homeflow a.txt b.txt            valida varios arquivos (saida com "nome: ")
// Codigo de saida: 0 = valido, 1 = invalido, 2 = erro de uso ou de leitura.

bool trace = false;
var arquivos = new List<string>();

foreach (string arg in args)
{
    if (arg == "--trace")
        trace = true;
    else if (arg.StartsWith("--"))
    {
        Console.WriteLine($"Erro: opcao desconhecida '{Validador.Escapar(arg)}'.");
        return 2;
    }
    else
        arquivos.Add(arg);
}

if (arquivos.Count == 0)
{
    Console.WriteLine("Uso: homeflow <arquivo.txt> [mais arquivos...] [--trace]");
    return 2;
}

int codigoFinal = 0;
foreach (string arquivo in arquivos)
{
    string prefixo = arquivos.Count > 1 ? $"{Validador.Escapar(arquivo)}: " : "";
    if (trace && arquivos.Count > 1)
        Console.WriteLine($"{Validador.Escapar(arquivo)}:");

    Resultado resultado = Validador.ValidarArquivo(arquivo, trace);
    Console.WriteLine(prefixo + resultado.Mensagem);

    // O codigo final e o pior entre os arquivos (2 > 1 > 0).
    codigoFinal = Math.Max(codigoFinal, resultado.Codigo);
}

return codigoFinal;
