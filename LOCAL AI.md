# Optional local AI table suggestions

RC4.1 alpha can classify a small selection with loose, space-separated columns. It can propose a first-row header, a table with all rows as data, or keeping the regular preview. The feature is experimental and has its own opt-in. It does not affect ordinary Ctrl+C or Ctrl+V.

## Set up on Windows x64

1. Extract the entire PasteLens portable ZIP. Download the official Windows x64 CPU package for llama.cpp build b13810 and the official SmolLM2-360M-Instruct Q8_0 GGUF for a first experiment. The measured download is 386,404,992 bytes. Both tested checkpoints had only one correct suggestion out of two, so review every result. PERFORMANCE.md gives the full comparison. Keep them in a separate local folder. The RC4.1 ZIP contains neither a model nor the runtime.
2. Run the following from the runtime folder in Command Prompt, adjusting the model filename. The server must listen on 127.0.0.1 and port 18081. Wait for the model to finish loading. If the port is already in use, close or reconfigure the program using it before turning on the feature.

~~~bat
llama-server.exe -m "smollm2-360m-instruct-q8_0.gguf" --host 127.0.0.1 --port 18081 -t 2 -tb 2 -c 1024 -np 1 -ngl 0 --reasoning off --offline --log-disable --no-webui --no-slots --no-cache-prompt --cache-ram 0 --no-agent --no-ui-mcp-proxy --cors-origins localhost --no-cors-credentials
~~~

3. Close any running PasteLens instance. From the extracted PasteLens folder, use another Command Prompt:

~~~bat
set PASTELENS_LOCAL_AI=1
app\PasteLens.exe
~~~

This setting applies to the launched process. Launch normally without the setting to hide the button. Close the separate model server to free its memory.

## Try a synthetic selection

Copy these three lines from a plain editor. Use two actual spaces at each column boundary.

~~~text
Name  ID  Amount
Maya  0007  -2.50
東京  0008  =1+1
~~~

Open the existing preview with Ctrl+Alt+Shift+V. Choose Word, Markdown, or Excel, then press Alt+A or click **Local AI suggestion**. Compare the suggestion to the original selection. To keep your clipboard as it was, press Escape. To use the reviewed result, press Alt+R and paste normally. An unanswered or rejected suggestion leaves the regular preview available. A new copy, profile change, loss of preview focus, or closing the preview invalidates an in-flight suggestion.

Eligibility is limited to standalone, unruled rectangular text with 3–8 physical lines, 2–4 columns delimited by runs of ASCII spaces, and up to 640 UTF-16 units. Confirmed Markdown, framed tables, TSV and rich copies continue through the RC4 paths. The column boundaries are fixed before the model sees the sample. Adjust the source yourself if those space runs do not represent your actual columns. The model can make a wrong classification and cannot repair embedded newlines, wrapped rows, or irregular columns.

For a headerless Markdown suggestion, the renderer adds an empty Markdown header row so the first source row stays data. Excel stages literal typed cells and apostrophe-guarded TSV as in RC4. The header decision does not change any Excel cell values.

## Privacy and limits

Clicking the suggestion button sends the eligible rows to your separately launched loopback process. PasteLens never sends them to an external inference service. Use only a trusted, local offline runtime on this port. The setup command disables the server web UI, slot inspection, logging and prompt caching. While an inference runs, the model server holds input in memory. The native paste hook does not contact the server.

The client uses one fixed IPv4 loopback address, bypasses proxies, refuses redirects, caps responses at 8 KiB and abandons the request at four seconds. PasteLens accepts a single digit only and builds every cell from the copied text. Data can still mislead the model about whether it is a table or a header. Review the preview. Model and backend behavior, including the Windows executable itself, still need a native smoke test.

[Official llama.cpp release b13810](https://github.com/ggml-org/llama.cpp/releases/tag/b13810)  
[Official SmolLM2-360M-Instruct GGUF](https://huggingface.co/HuggingFaceTB/SmolLM2-360M-Instruct-GGUF)  
[Official Qwen3-0.6B GGUF](https://huggingface.co/Qwen/Qwen3-0.6B-GGUF)
