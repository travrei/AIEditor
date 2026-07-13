# AIEditor: guia para agentes

## Visão geral

Este repositório contém um aplicativo de console em .NET 10 que transforma uma live em um corte para YouTube:

1. `Program.cs` limpa/prepara `output/` e orquestra o fluxo.
2. `FfmpegService.cs` extrai o áudio e corta/concatena os trechos selecionados.
3. `WhisperService.cs` executa o Whisper local e converte o JSON gerado em segmentos de fala temporizados.
4. `OpenAiVideoAnalyst.cs` envia apenas a transcrição a uma API compatível com OpenAI para selecionar os cortes.

O projeto é deliberadamente pequeno: não introduza camadas, frameworks ou dependências novas sem necessidade clara.

## Ambiente e execução

- SDK: .NET 10 (`net10.0`).
- Executável externo obrigatório: `ffmpeg`, disponível no `PATH`.
- Executável externo obrigatório: o `whisper-cli` do [whisper.cpp](https://github.com/ggml-org/whisper.cpp), compilado com Vulkan para usar a GPU AMD. Por padrão, o projeto usa `.tools/whisper.cpp/build/bin/whisper-cli`, o modelo `.tools/whisper-models/ggml-large-v3-turbo.bin` e o VAD `.tools/whisper-models/ggml-silero-v6.2.0.bin`. Use `WHISPER_CPP_COMMAND`, `WHISPER_CPP_MODEL_PATH`, `WHISPER_VAD_MODEL_PATH`, `WHISPER_LANGUAGE`, `WHISPER_GPU_DEVICE` e `WHISPER_THREADS` para sobrescrever essa configuração.
- A curadoria usa `POST {OPENAI_BASE_URL}/chat/completions`. Defina `OPENAI_BASE_URL` (incluindo `/v1` quando exigido pelo provedor) e `OPENAI_MODEL`; defina `OPENAI_API_KEY` se o servidor exigir autenticação. Nunca adicione chaves de API ao código, arquivos de projeto ou controle de versão.
- O fluxo atual espera um vídeo em `input/` e grava arquivos temporários e o resultado em `output/`. Ambos são caminhos operacionais; não os use para código-fonte.

Comandos úteis:

```bash
dotnet restore
dotnet build
dotnet run
```

Antes de executar `dotnet run`, confira o caminho de entrada codificado em `Program.cs`. A execução remove e recria `output/`.
Para gerar apenas a transcrição, sem configurar nem chamar a API de IA, defina `INPUT_VIDEO_PATH` e `TRANSCRIBE_ONLY=true`. O resultado é salvo em `output/transcript/<nome-do-vídeo>.json`.
Para refazer somente a seleção de cortes usando uma transcrição já gerada, defina `REUSE_TRANSCRIPTION=true`; isso preserva `output/` e não executa FFmpeg nem Whisper.

## Convenções de implementação

- Use C# idiomático com tipos anuláveis habilitados e `async`/`await` ponta a ponta para I/O e processos externos.
- Preserve o namespace `AIEditor` e mantenha a orquestração em `Program` simples.
- Trate toda saída do modelo como não confiável: o formato esperado é `{"segments":[...]}` com `start` e `end` em `HH:MM:SS`. Mudanças no prompt devem continuar exigindo JSON puro e devem ser acompanhadas de validação/desserialização compatível.
- Ao montar argumentos do FFmpeg, mantenha os caminhos entre aspas e cheque o código de saída. Prefira mudanças que não quebrem nomes de arquivos com espaços.
- Mantenha a ordem dos segmentos retornados; ela define a sequência do vídeo final.
- Mensagens ao usuário existentes estão em português/inglês misturados. Em código novo, prefira mensagens objetivas em português, salvo quando preservar um texto já estabelecido.

## Verificação e escopo de mudanças

- Após editar código, execute ao menos `dotnet build`; use `dotnet restore` primeiro se `obj/project.assets.json` ainda não existir.
- Não execute o pipeline completo sem um arquivo de entrada apropriado, Whisper local configurado e um endpoint de IA configurado, pois ele chama serviços externos e apaga `output/`.
- Não versione `bin/`, `obj/`, mídia de entrada, áudio extraído ou vídeos gerados. Atualize `.gitignore` se novos artefatos locais forem introduzidos.
- Preserve alterações não relacionadas já presentes no diretório de trabalho.
