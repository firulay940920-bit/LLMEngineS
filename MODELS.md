# Modelos Soportados / Recommended Models 🧠

LLMEngineS funciona con cualquier modelo en formato `.gguf`. Para empezar rápidamente, aquí tienes los enlaces directos a los modelos recomendados que han sido probados y ofrecen un excelente rendimiento en tareas de código y asistencia general. 

Para instalarlos, simplemente cópialos en la carpeta `model/` junto a tu archivo `LLMEngineS.exe` (crea la carpeta si no existe) o usa el **Gestor de Descargas integrado en la propia aplicación**.

## Enlaces de Descarga Directa (HuggingFace)

### 1. Qwen 2.5 Coder 7B Instruct (Recomendado para Modo Agente)
El mejor modelo de su tamaño para programación, lógica y uso de herramientas XML.  
- **Tamaño:** ~5.4 GB
- **Precisión:** Q5_K_M
- 📥 **Descarga Directa:** [qwen2.5-coder-7b-instruct-q5_k_m.gguf](https://huggingface.co/Qwen/Qwen2.5-Coder-7B-Instruct-GGUF/resolve/main/qwen2.5-coder-7b-instruct-q5_k_m.gguf)

### 2. Qwen 2.5 2B (Ultra Rápido y Ligero)
Perfecto para laptops sin GPU dedicada o cuando necesitas respuestas instantáneas de chat con muy bajo consumo de RAM.  
- **Tamaño:** ~1.3 GB
- **Precisión:** Q4_K_M
- 📥 **Descarga Directa:** [qwen2.5-2b-instruct-q4_k_m.gguf](https://huggingface.co/Qwen/Qwen2.5-2B-Instruct-GGUF/resolve/main/qwen2.5-2b-instruct-q4_k_m.gguf)

### 3. Gemma 2B IT (Asistente General Ligero)
Modelo desarrollado por Google, excelente para escritura creativa, traducciones y respuestas rápidas.
- **Tamaño:** ~2.7 GB
- **Precisión:** Q4_K_M
- 📥 **Descarga Directa:** [gemma-2b-it-q4_k_m.gguf](https://huggingface.co/google/gemma-2b-it-GGUF/resolve/main/gemma-2b-it-q4_k_m.gguf)

### 4. Gemma 7B Coding (Alta Precisión)
Modelo robusto para proyectos extensos y razonamiento lógico avanzado.
- **Tamaño:** ~7.3 GB
- **Precisión:** Q4_K_M
- 📥 **Descarga Directa:** [gemma-7b-it-q4_k_m.gguf](https://huggingface.co/google/gemma-7b-it-GGUF/resolve/main/gemma-7b-it-q4_k_m.gguf)

---
> 💡 **Tip:** Puedes descargar más versiones de cuantización (ej. Q8, Q3) directamente buscando en [HuggingFace GGUF Models](https://huggingface.co/models?search=gguf). Mientras más alto el número (Q8), mejor calidad pero mayor consumo de RAM/VRAM.
