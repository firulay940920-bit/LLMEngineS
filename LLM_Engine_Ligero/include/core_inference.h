#pragma once
#include <string>
#include <atomic>
#include <mutex>
#include <thread>
#include <functional>

struct InferenceConfig {
    std::string model_path;
    int n_threads = 2;
    int n_ctx = 2048;
    bool use_gpu = true;
    bool context_in_ram = true;
};

class CoreInference {
public:
    CoreInference();
    ~CoreInference();

    bool load_model(const InferenceConfig& config);
    void unload_model();
    void generate(const std::string& prompt);
    void stop();

    // The shared buffer mechanism
    std::string get_new_tokens();
    bool is_generating() const;

private:
    void generate_thread_func(std::string prompt);

    std::atomic<bool> m_stop_requested{false};
    std::atomic<bool> m_is_generating{false};

    std::mutex m_mutex;
    std::string m_token_buffer;

    std::thread m_worker_thread;

    // llama.cpp context
    struct llama_model* m_model = nullptr;
    struct llama_context* m_ctx = nullptr;
};
