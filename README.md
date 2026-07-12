# LLMEngineS 🚀

[🇪🇸 Español](#español) | [🇬🇧 English](#english)

---

<a id="español"></a>
## 🇪🇸 Español

Bienvenido a **LLMEngineS**, un motor de Inteligencia Artificial Local de vanguardia creado desde cero para ser ultrarrápido, ligero y profundamente integrado con tu sistema operativo. Olvídate de las pesadas aplicaciones web; esta es una aplicación de escritorio **nativa (WinUI 3)** impulsada directamente por una integración personalizada de `llama.cpp` en C++.

### 🌟 Características Principales

#### 💻 Optimización Profunda de CPU y Dominio del Hardware
- **Auto-Detección de Núcleos Físicos (WMI):** A diferencia de las apps típicas que se confunden con el Hyper-Threading (Núcleos lógicos) y ralentizan tu generación de IA, LLMEngineS utiliza WMI (Windows Management Instrumentation) para detectar exactamente cuántos **núcleos físicos de alto rendimiento** tiene tu procesador. Esto garantiza el máximo absoluto de Tokens/Segundo posibles.
- **Salvavidas de VRAM (Contexto en RAM):** ¿Tienes una GPU modesta? No hay problema. Puedes activar la opción **"Keep Context in RAM"**. Esto desvía la gigantesca huella de memoria del "KV Cache" a tu RAM estándar del sistema, liberando tu VRAM estrictamente para los pesos de la Red Neuronal.
- **Aceleración GPU Intercambiable:** Enciende o apaga la descarga a GPU con un solo interruptor en los Ajustes.

#### 🤖 Verdaderas Capacidades de Agente
LLMEngineS no es solo un chatbot; es un programador. Cuando cambias al **Modo Agente**, le das a la IA las llaves de tu sistema de archivos:
- **Llamadas a Herramientas Basadas en XML:** El modelo se adhiere estrictamente a formatos XML `<think>`, `<tool>`, y `<file>` para planear, escribir y ejecutar código en tu proyecto.
- **Motor Anti-Bucles:** Hemos diseñado una arquitectura blindada que inyecta recordatorios de seguridad directamente antes de que la IA responda, neutralizando por completo la notoria "amnesia de contexto" y los bucles infinitos.

#### 📦 Gestión de Modelos Integrada
- **Descargador GGUF Integrado:** Pega un enlace directo (ej. de HuggingFace) en el diálogo *Cargar Modelo*. El motor lo descargará directamente en la carpeta `model/`, mostrando una barra de progreso nativa.
- **Cero Configuración:** Cualquier archivo `.gguf` que dejes en el directorio `model/` junto al ejecutable es reconocido instantáneamente.

### ⚙️ ¿Cómo Funciona? (Arquitectura)

LLMEngineS divide el trabajo de forma inteligente entre una interfaz C# veloz y un motor C++ implacable.

```text
+-----------------------+        P/Invoke        +---------------------------+
|    C# (WinUI 3)       |  <------------------>  |    C++ (LLMDll.dll)       |
|  [ LLMEngineWinUI ]   |   Pasa el Prompt y     | [ LLM_Engine_Ligero ]     |
+-----------+-----------+   Ajustes de Hardware  +-------------+-------------+
            |                                                  |
            v                                                  v
+-----------------------+                        +---------------------------+
| Interfaz de Usuario   |                        | Motor LLaMA (llama.cpp)   |
| Gestor de Agentes     |                        | Manejo de Hilos (Threads) |
| Gestor de Descargas   |                        | KV Cache y Pesos (Weights)|
+-----------------------+                        +---------------------------+
```

#### Flujo de Hardware Híbrido (GPU + RAM)
Cuando activas "Keep Context in RAM", el motor separa la carga de esta forma:

```text
       [ Tarea de Inferencia ]
                 |
      +----------+-----------+
      |                      |
      v                      v
[ GPU (VRAM) ]          [ CPU + RAM ]
Carga pesada de         Almacenamiento de
Pesos (Weights)         Historial / Contexto
del Modelo              (KV Cache)
```

#### Flujo del Modo Agente
El modelo interactúa de forma autónoma con tu sistema hasta terminar la tarea:

```text
1. Usuario Pide Tarea -> 2. Motor Razona en <think> -> 3. Llama a Herramienta
                                                             |
   [ Fin del Proceso ] <---- 5. Motor Analiza Resultado <----+ 4. C# Modifica 
     Muestra Resumen                                              Sistema de Archivos
```

---

<br><br>

<a id="english"></a>
## 🇬🇧 English

Welcome to **LLMEngineS**, a state-of-the-art Local AI Engine built from the ground up to be ultra-fast, lightweight, and deeply integrated with your operating system. Forget about bulky web apps; this is a **native Windows UI (WinUI 3)** desktop application powered directly by a custom C++ integration of `llama.cpp` under the hood.

### 🌟 Key Features

#### 💻 Deep CPU Optimization & Hardware Mastery
- **Physical Core Auto-Detection (WMI):** Unlike typical apps that get confused by Hyper-Threading (Logical Cores) and slow down your AI generation, LLMEngineS uses Windows Management Instrumentation (WMI) to detect exactly how many **physical performance cores** your silicon has. This guarantees the absolute maximum Tokens/Second possible on CPU-only or mixed-inference setups.
- **VRAM Lifesaver (Context in RAM):** Got a modest GPU? No problem. You can toggle **Keep Context in RAM**. This offloads the massive KV Cache memory footprint to your standard system RAM, freeing up your VRAM strictly for the Neural Network weights.
- **GPU Acceleration Toggle:** Turn GPU offloading on or off with a single switch in the settings, effortlessly adapting to any hardware limits.

#### 🤖 True Agentic Capabilities
LLMEngineS is not just a chatbot; it's a programmer. When you switch to **Agent Mode**, you give the LLM the keys to your filesystem:
- **XML-Based Tool Calling:** The model strictly adheres to `<think>`, `<tool>`, and `<file>` XML formats to plan, write, and execute code in your project.
- **Anti-Loop Engine:** We’ve designed a bulletproof prompting and termination architecture that injects system safety reminders directly before the AI answers, completely neutralizing the notorious "context amnesia" or infinite generation loops present in open-weight models.

#### 📦 Seamless Model Management
- **Built-In GGUF Downloader:** Why mess with terminal commands to get models? Paste a direct link (e.g. from HuggingFace) straight into the app's *Load Model* dialog. The engine will download it directly into the `model/` folder, showing a native progress bar.
- **Zero Configuration:** Any `.gguf` file dropped into the `model/` directory alongside the executable is instantly recognized and listed for a 1-click load.

### ⚙️ How it Works (Architecture)

LLMEngineS smartly divides the workload between a blazing fast C# frontend and a relentless C++ backend.

```text
+-----------------------+        P/Invoke        +---------------------------+
|    C# (WinUI 3)       |  <------------------>  |    C++ (LLMDll.dll)       |
|  [ LLMEngineWinUI ]   |   Pass Prompt and      | [ LLM_Engine_Ligero ]     |
+-----------+-----------+   Hardware Settings    +-------------+-------------+
            |                                                  |
            v                                                  v
+-----------------------+                        +---------------------------+
| User Interface        |                        | LLaMA Engine (llama.cpp)  |
| Agent Manager         |                        | Threading Management      |
| Download Manager      |                        | KV Cache & Weights        |
+-----------------------+                        +---------------------------+
```

#### Hybrid Hardware Flow (GPU + RAM)
When you toggle "Keep Context in RAM", the engine splits the load like this:

```text
       [ Inference Task ]
                 |
      +----------+-----------+
      |                      |
      v                      v
[ GPU (VRAM) ]          [ CPU + RAM ]
Heavy lifting of        Storage of Chat
Neural Network          History / Context
Weights                 (KV Cache)
```

#### Agent Mode Workflow
The model interacts autonomously with your system until the task is complete:

```text
1. User Requests Task -> 2. Engine Reasons in <think> -> 3. Calls a Tool
                                                               |
   [ Task Completed ] <---- 5. Engine Analyzes Result <--------+ 4. C# Modifies 
     Shows Summary                                                  File System
```
