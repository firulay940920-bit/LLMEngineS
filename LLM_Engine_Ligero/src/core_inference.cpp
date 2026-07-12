#include "core_inference.h"
#include "llama.h"
#include <iostream>
#include <vector>
#include <stdexcept>

// Funciones auxiliares locales para el manejo de llama_batch
static void helper_batch_add(struct llama_batch & batch, llama_token id, llama_pos pos, const std::vector<int32_t> & seq_ids, bool logits) {
    batch.token[batch.n_tokens] = id;
    batch.pos[batch.n_tokens] = pos;
    batch.n_seq_id[batch.n_tokens] = (int32_t)seq_ids.size();
    for (size_t i = 0; i < seq_ids.size(); i++) {
        batch.seq_id[batch.n_tokens][i] = seq_ids[i];
    }
    batch.logits[batch.n_tokens] = logits;
    batch.n_tokens++;
}

static void helper_batch_clear(struct llama_batch & batch) {
    batch.n_tokens = 0;
}

CoreInference::CoreInference() {
    llama_backend_init();
}

CoreInference::~CoreInference() {
    unload_model();
    llama_backend_free();
}

bool CoreInference::load_model(const InferenceConfig& config) {
    unload_model();

    llama_model_params model_params = llama_model_default_params();
    model_params.n_gpu_layers = config.use_gpu ? 99 : 0;   
    model_params.use_mmap = true;    
    model_params.use_mlock = false;  

    m_model = llama_load_model_from_file(config.model_path.c_str(), model_params);
    if (!m_model) {
        std::cerr << "Fallo crítico: No se pudo cargar la estructura del modelo." << std::endl;
        return false;
    }

    llama_context_params ctx_params = llama_context_default_params();
    ctx_params.n_ctx = config.n_ctx;
    ctx_params.n_batch = config.n_ctx; // Fix batch size limit abort!
    ctx_params.n_threads = config.n_threads;
    ctx_params.n_threads_batch = config.n_threads;
    ctx_params.offload_kqv = !config.context_in_ram;

    m_ctx = llama_new_context_with_model(m_model, ctx_params);
    if (!m_ctx) {
        std::cerr << "Fallo al inicializar el contexto." << std::endl;
        return false;
    }

    return true;
}

void CoreInference::stop() {
    if (m_is_generating) {
        m_stop_requested = true;
    }
}

void CoreInference::unload_model() {
    stop();
    if (m_worker_thread.joinable()) {
        m_worker_thread.join();
    }
    if (m_ctx) {
        llama_free(m_ctx);
        m_ctx = nullptr;
    }
    if (m_model) {
        llama_free_model(m_model);
        m_model = nullptr;
    }
}

std::string CoreInference::get_new_tokens() {
    std::lock_guard<std::mutex> lock(m_mutex);
    std::string new_tokens = m_token_buffer;
    m_token_buffer.clear();
    return new_tokens;
}

bool CoreInference::is_generating() const {
    return m_is_generating;
}

void CoreInference::generate(const std::string& prompt) {
    if (m_is_generating) return; 
    if (!m_ctx || !m_model) return;

    if (m_worker_thread.joinable()) {
        m_worker_thread.join();
    }

    m_stop_requested = false;
    m_is_generating = true;

    m_worker_thread = std::thread(&CoreInference::generate_thread_func, this, prompt);
}

void CoreInference::generate_thread_func(std::string prompt) {
    llama_memory_clear(llama_get_memory(m_ctx), false);

    const llama_vocab * vocab = llama_model_get_vocab(m_model);
    
    std::vector<llama_token> tokens_list;
    tokens_list.resize(prompt.size() + 2);
    
    int n_tokens = llama_tokenize(vocab, prompt.c_str(), (int32_t)prompt.size(), tokens_list.data(), (int32_t)tokens_list.size(), true, false);
    if (n_tokens < 0) {
        tokens_list.resize(-n_tokens);
        n_tokens = llama_tokenize(vocab, prompt.c_str(), (int32_t)prompt.size(), tokens_list.data(), (int32_t)tokens_list.size(), true, false);
    }
    tokens_list.resize(n_tokens);

    int batch_size = (int)tokens_list.size() > 512 ? (int)tokens_list.size() : 512;
    llama_batch batch = llama_batch_init(batch_size, 0, 1);
    for (size_t i = 0; i < tokens_list.size(); i++) {
        helper_batch_add(batch, tokens_list[i], (llama_pos)i, { 0 }, false);
    }
    batch.logits[batch.n_tokens - 1] = true;

    if (llama_decode(m_ctx, batch) != 0) {
        std::cerr << "Error crítico en llama_decode al procesar el prompt inicial." << std::endl;
        m_is_generating = false;
        llama_batch_free(batch);
        return;
    }

    int n_cur = batch.n_tokens;
    int n_decode = 0;
    
    // Dynamic max decode based on remaining context
    int n_ctx = llama_n_ctx(m_ctx);
    int n_max_decode = n_ctx - n_cur;
    if (n_max_decode < 0) n_max_decode = 0;

    int n_vocab = llama_vocab_n_tokens(vocab);

    while (n_decode <= n_max_decode && !m_stop_requested) {
        auto * logits = llama_get_logits_ith(m_ctx, batch.n_tokens - 1);
        
        llama_token new_token_id = 0;
        float max_logit = logits[0];
        for (int i = 1; i < n_vocab; i++) {
            if (logits[i] > max_logit) {
                max_logit = logits[i];
                new_token_id = i;
            }
        }

        if (new_token_id == llama_token_eos(vocab)) {
            break; 
        }

        char buf[128];
        int n = llama_token_to_piece(vocab, new_token_id, buf, sizeof(buf), 0, true);
        if (n < 0) {
            break;
        }
        
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_token_buffer.append(buf, n);
        }

        helper_batch_clear(batch);
        helper_batch_add(batch, new_token_id, n_cur, { 0 }, true);

        if (llama_decode(m_ctx, batch) != 0) {
            break;
        }

        n_cur += 1;
        n_decode += 1;
    }

    llama_batch_free(batch);
    m_is_generating = false;
}

// C API Wrappers for C# Interop
extern "C" {
    __declspec(dllexport) void* Engine_Create() {
        return new CoreInference();
    }
    
    __declspec(dllexport) void Engine_Destroy(void* ptr) {
        if(ptr) delete static_cast<CoreInference*>(ptr);
    }
    
    __declspec(dllexport) bool Engine_LoadModel(void* ptr, const char* path, int threads, int ctx, bool use_gpu, bool context_in_ram) {
        if(!ptr) return false;
        InferenceConfig cfg;
        cfg.model_path = path;
        cfg.n_threads = threads;
        cfg.n_ctx = ctx;
        cfg.use_gpu = use_gpu;
        cfg.context_in_ram = context_in_ram;
        return static_cast<CoreInference*>(ptr)->load_model(cfg);
    }
    
    __declspec(dllexport) void Engine_UnloadModel(void* ptr) {
        if(ptr) static_cast<CoreInference*>(ptr)->unload_model();
    }
    
    __declspec(dllexport) void Engine_Generate(void* ptr, const char* prompt) {
        if(ptr) static_cast<CoreInference*>(ptr)->generate(prompt);
    }
    
    __declspec(dllexport) void Engine_Stop(void* ptr) {
        if(ptr) static_cast<CoreInference*>(ptr)->stop();
    }
    
    __declspec(dllexport) bool Engine_IsGenerating(void* ptr) {
        if(!ptr) return false;
        return static_cast<CoreInference*>(ptr)->is_generating();
    }
    
    __declspec(dllexport) const char* Engine_GetNewTokens(void* ptr) {
        if(!ptr) return "";
        static thread_local std::string last_tokens;
        last_tokens = static_cast<CoreInference*>(ptr)->get_new_tokens();
        return last_tokens.c_str();
    }
}
