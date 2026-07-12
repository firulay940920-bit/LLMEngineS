#include "imgui.h"
#include "imgui_impl_glfw.h"
#include "imgui_impl_opengl3.h"
#include <GLFW/glfw3.h>
#include <iostream>
#include <fstream>
#include <string>
#include <vector>
#include <math.h>
#include "core_inference.h"
#include "IconsFontAwesome6.h"

#ifdef _WIN32
#include <windows.h>
#include <shobjidl.h>
#include <dwmapi.h>
#pragma comment(lib, "dwmapi.lib")
#pragma comment(linker, "/SUBSYSTEM:windows /ENTRY:mainCRTStartup")
#define GLFW_EXPOSE_NATIVE_WIN32
#include <GLFW/glfw3native.h>

std::string GetExecutableDir() {
    char path[MAX_PATH];
    GetModuleFileNameA(NULL, path, MAX_PATH);
    std::string full_path = path;
    size_t pos = full_path.find_last_of("\\/");
    return (pos != std::string::npos) ? full_path.substr(0, pos) : "";
}
std::string GetResourcesDir() {
    return GetExecutableDir() + "\\Resources";
}
#else
std::string GetResourcesDir() {
    return "Resources";
}
#endif

static void glfw_error_callback(int error, const char* description) {
    std::cerr << "GLFW Error " << error << ": " << description << std::endl;
}

static bool g_is_dragging = false;
static double g_drag_start_x = 0;
static double g_drag_start_y = 0;

struct Profile {
    std::string name;
    std::string model_path;
    int threads = 4;
    int ctx = 2048;
};

enum ViewState {
    VIEW_PROFILES,
    VIEW_SETTINGS,
    VIEW_CHAT
};

struct ChatMessage {
    bool is_user;
    std::string text;
};

// Funciones Auxiliares
std::string OpenFileDialog() {
    std::string filePath = "";
#ifdef _WIN32
    HRESULT hr = CoInitializeEx(NULL, COINIT_APARTMENTTHREADED | COINIT_DISABLE_OLE1DDE);
    if (SUCCEEDED(hr)) {
        IFileOpenDialog *pFileOpen;
        hr = CoCreateInstance(CLSID_FileOpenDialog, NULL, CLSCTX_ALL, IID_IFileOpenDialog, reinterpret_cast<void**>(&pFileOpen));
        if (SUCCEEDED(hr)) {
            COMDLG_FILTERSPEC rgSpec[] = { { L"GGUF Models", L"*.gguf" }, { L"All Files", L"*.*" } };
            pFileOpen->SetFileTypes(2, rgSpec);
            hr = pFileOpen->Show(NULL);
            if (SUCCEEDED(hr)) {
                IShellItem *pItem;
                hr = pFileOpen->GetResult(&pItem);
                if (SUCCEEDED(hr)) {
                    PWSTR pszFilePath;
                    hr = pItem->GetDisplayName(SIGDN_FILESYSPATH, &pszFilePath);
                    if (SUCCEEDED(hr)) {
                        char buffer[512];
                        size_t charsConverted = 0;
                        wcstombs_s(&charsConverted, buffer, 512, pszFilePath, 511);
                        filePath = buffer;
                        CoTaskMemFree(pszFilePath);
                    }
                    pItem->Release();
                }
            }
            pFileOpen->Release();
        }
        CoUninitialize();
    }
#endif
    return filePath;
}

void ApplyGeminiStyle() {
    ImGuiStyle& style = ImGui::GetStyle();
    ImVec4* colors = style.Colors;
    
    // Tema muy claro o muy oscuro moderno. Usaremos un modo oscuro limpio tipo Gemini/Claude.
    colors[ImGuiCol_WindowBg]           = ImVec4(0.08f, 0.08f, 0.09f, 1.00f);
    colors[ImGuiCol_ChildBg]            = ImVec4(0.08f, 0.08f, 0.09f, 1.00f);
    colors[ImGuiCol_PopupBg]            = ImVec4(0.12f, 0.12f, 0.14f, 1.00f);
    colors[ImGuiCol_Border]             = ImVec4(0.18f, 0.18f, 0.20f, 1.00f);
    colors[ImGuiCol_BorderShadow]       = ImVec4(0.00f, 0.00f, 0.00f, 0.00f);
    colors[ImGuiCol_FrameBg]            = ImVec4(0.15f, 0.15f, 0.17f, 1.00f);
    colors[ImGuiCol_FrameBgHovered]     = ImVec4(0.20f, 0.20f, 0.22f, 1.00f);
    colors[ImGuiCol_FrameBgActive]      = ImVec4(0.25f, 0.25f, 0.28f, 1.00f);
    colors[ImGuiCol_Button]             = ImVec4(0.15f, 0.15f, 0.17f, 1.00f); 
    colors[ImGuiCol_ButtonHovered]      = ImVec4(0.20f, 0.20f, 0.22f, 1.00f);
    colors[ImGuiCol_ButtonActive]       = ImVec4(0.25f, 0.25f, 0.28f, 1.00f);
    colors[ImGuiCol_Text]               = ImVec4(0.95f, 0.95f, 0.96f, 1.00f);
    colors[ImGuiCol_TextDisabled]       = ImVec4(0.60f, 0.60f, 0.63f, 1.00f);
    
    // Bordes super redondeados
    style.WindowRounding    = 16.0f;
    style.ChildRounding     = 16.0f;
    style.FrameRounding     = 24.0f; // Inputs tipo píldora
    style.PopupRounding     = 12.0f;
    style.ScrollbarRounding = 12.0f;
    style.GrabRounding      = 12.0f;

    style.WindowPadding     = ImVec2(24.0f, 24.0f);
    style.FramePadding      = ImVec2(16.0f, 14.0f);
    style.ItemSpacing       = ImVec2(16.0f, 16.0f);
    style.WindowBorderSize  = 0.0f;
    style.FrameBorderSize   = 0.0f;
}

int main(int, char**) {
#ifdef _WIN32
    SetDllDirectoryA(GetResourcesDir().c_str());
#endif

    glfwSetErrorCallback(glfw_error_callback);
    if (!glfwInit()) return 1;

    glfwWindowHint(GLFW_CONTEXT_VERSION_MAJOR, 3);
    glfwWindowHint(GLFW_CONTEXT_VERSION_MINOR, 0);
    glfwWindowHint(GLFW_DECORATED, GLFW_FALSE); 
    glfwWindowHint(GLFW_TRANSPARENT_FRAMEBUFFER, GLFW_TRUE); 

    GLFWwindow* window = glfwCreateWindow(1000, 750, "Asistente AI", nullptr, nullptr);
    if (!window) return 1;

#ifdef _WIN32
    HWND hwnd = glfwGetWin32Window(window);
    int attribute = 2; // DWMWCP_ROUND
    DwmSetWindowAttribute(hwnd, 33, &attribute, sizeof(attribute)); // DWMWA_WINDOW_CORNER_PREFERENCE
#endif
    
    const GLFWvidmode* mode = glfwGetVideoMode(glfwGetPrimaryMonitor());
    glfwSetWindowPos(window, (mode->width - 1000) / 2, (mode->height - 750) / 2);
    glfwMakeContextCurrent(window);
    glfwSwapInterval(1); 

    IMGUI_CHECKVERSION();
    ImGui::CreateContext();
    ImGuiIO& io = ImGui::GetIO(); (void)io;
    
    // Cargar fuente principal
    std::string font_inter = GetResourcesDir() + "\\Inter.ttf";
    ImFont* main_font = io.Fonts->AddFontFromFileTTF(font_inter.c_str(), 17.0f);
    if (!main_font) {
        std::cerr << "No se pudo cargar Inter.ttf desde " << font_inter << "\n";
        return 1;
    }
    
    // Cargar FontAwesome
    ImFontConfig config;
    config.MergeMode = true;
    config.GlyphMinAdvanceX = 13.0f; 
    static const ImWchar icon_ranges[] = { ICON_MIN_FA, ICON_MAX_16_FA, 0 };
    std::string font_fa = GetResourcesDir() + "\\fa-solid-900.ttf";
    if (!io.Fonts->AddFontFromFileTTF(font_fa.c_str(), 16.0f, &config, icon_ranges)) {
        std::cerr << "No se pudo cargar fa-solid-900.ttf desde " << font_fa << "\n";
        return 1;
    }
    
    ApplyGeminiStyle();
    ImGui_ImplGlfw_InitForOpenGL(window, true);
    ImGui_ImplOpenGL3_Init("#version 130");

    CoreInference engine;

    // Estado de la App
    ViewState current_view = VIEW_PROFILES;
    std::vector<Profile> profiles;
    Profile active_profile;
    
    std::string profiles_path = GetResourcesDir() + "\\profiles.txt";
    std::ifstream in(profiles_path);
    if (in.is_open()) {
        std::string line;
        while (std::getline(in, line)) {
            Profile p; p.name = line;
            std::getline(in, p.model_path);
            std::string tmp;
            std::getline(in, tmp); p.threads = std::stoi(tmp.empty() ? "4" : tmp);
            std::getline(in, tmp); p.ctx = std::stoi(tmp.empty() ? "2048" : tmp);
            profiles.push_back(p);
        }
        in.close();
    }
    if (profiles.empty()) {
        Profile p1; p1.name = "Mi Asistente Local"; p1.model_path = "";
        profiles.push_back(p1);
    }

    char new_profile_name[64] = "";
    char prompt_buffer[2048] = "";
    std::vector<ChatMessage> chat_messages;
    bool needs_scroll = false;
    float start_time = (float)glfwGetTime();

    while (!glfwWindowShouldClose(window)) {
        glfwWaitEventsTimeout(0.016); // Para animaciones

        ImGui_ImplOpenGL3_NewFrame();
        ImGui_ImplGlfw_NewFrame();
        ImGui::NewFrame();

        if (engine.is_generating()) {
            std::string new_text = engine.get_new_tokens();
            if (!new_text.empty()) {
                if (!chat_messages.empty() && !chat_messages.back().is_user) {
                    chat_messages.back().text += new_text;
                } else {
                    chat_messages.push_back({false, new_text});
                }
                needs_scroll = true;
            }
        }

        int display_w, display_h;
        glfwGetFramebufferSize(window, &display_w, &display_h);
        
        // Ventana principal invisible para tomar todo el espacio
        ImGui::SetNextWindowPos(ImVec2(0, 0));
        ImGui::SetNextWindowSize(ImVec2((float)display_w, (float)display_h));
        ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(0, 0));
        ImGui::Begin("MainUI", nullptr, ImGuiWindowFlags_NoTitleBar | ImGuiWindowFlags_NoMove | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoBringToFrontOnFocus);
        
        // --- CUSTOM HEADER (Drag, Min, Close) ---
        float header_h = 50.0f;
        ImGui::SetCursorPos(ImVec2(0,0));
        ImGui::BeginChild("Header", ImVec2((float)display_w, header_h), false, ImGuiWindowFlags_NoScrollbar);
        
        // Drag logic
        if (ImGui::IsWindowHovered() && ImGui::IsMouseClicked(0)) {
            g_is_dragging = true;
            glfwGetCursorPos(window, &g_drag_start_x, &g_drag_start_y);
        }
        if (g_is_dragging && ImGui::IsMouseDragging(0)) {
            double cx, cy; glfwGetCursorPos(window, &cx, &cy);
            int wx, wy; glfwGetWindowPos(window, &wx, &wy);
            glfwSetWindowPos(window, wx + (int)(cx - g_drag_start_x), wy + (int)(cy - g_drag_start_y));
        }
        if (ImGui::IsMouseReleased(0)) g_is_dragging = false;

        // Botones de control ventana
        ImGui::SetCursorPos(ImVec2(display_w - 90, 10));
        ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0,0,0,0));
        if (ImGui::Button(ICON_FA_MINUS, ImVec2(35, 30))) {
            glfwIconifyWindow(window);
        }
        ImGui::SameLine();
        ImGui::PushStyleColor(ImGuiCol_Text, ImVec4(1.0f, 0.4f, 0.4f, 1.0f));
        if (ImGui::Button(ICON_FA_XMARK, ImVec2(35, 30))) {
            glfwSetWindowShouldClose(window, true);
        }
        ImGui::PopStyleColor(2);
        
        // Boton Back (si no estamos en profiles)
        if (current_view != VIEW_PROFILES) {
            ImGui::SetCursorPos(ImVec2(20, 10));
            ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0,0,0,0));
            if (ImGui::Button(ICON_FA_ARROW_LEFT " Volver", ImVec2(100, 30))) {
                current_view = VIEW_PROFILES;
                if(engine.is_generating()) engine.stop();
                engine.unload_model();
            }
            ImGui::PopStyleColor();
        }
        ImGui::EndChild();

        // --- VISTAS ---
        ImGui::SetCursorPos(ImVec2(0, header_h));
        ImGui::BeginChild("Content", ImVec2((float)display_w, (float)display_h - header_h), false);

        if (current_view == VIEW_PROFILES) {
            float center_w = 400.0f;
            ImGui::SetCursorPos(ImVec2((display_w - center_w)/2, 50));
            ImGui::BeginChild("ProfileCenter", ImVec2(center_w, 600));
            
            ImGui::PushFont(io.Fonts->Fonts[0]);
            ImGui::TextDisabled("BIENVENIDO");
            ImGui::SetWindowFontScale(1.5f);
            ImGui::Text("Selecciona un perfil");
            ImGui::SetWindowFontScale(1.0f);
            ImGui::Spacing(); ImGui::Spacing();
            
            for (int i = 0; i < profiles.size(); ++i) {
                ImGui::PushID(i);
                if (ImGui::Button(profiles[i].name.c_str(), ImVec2(center_w - 50, 60))) {
                    active_profile = profiles[i];
                    chat_messages.clear();
                    current_view = VIEW_CHAT;
                }
                ImGui::SameLine();
                if (ImGui::Button(ICON_FA_GEAR, ImVec2(40, 60))) {
                    active_profile = profiles[i];
                    current_view = VIEW_SETTINGS;
                }
                ImGui::PopID();
                ImGui::Spacing();
            }

            ImGui::Separator();
            ImGui::Spacing();
            
            ImGui::InputTextWithHint("##newp", "Nombre del nuevo perfil...", new_profile_name, IM_ARRAYSIZE(new_profile_name));
            if (ImGui::Button(ICON_FA_PLUS " Crear Perfil", ImVec2(center_w, 45))) {
                if (strlen(new_profile_name) > 0) {
                    Profile p; p.name = new_profile_name;
                    profiles.push_back(p);
                    new_profile_name[0] = '\0';
                }
            }
            ImGui::PopFont();
            ImGui::EndChild();

        } else if (current_view == VIEW_SETTINGS) {
            float center_w = 500.0f;
            ImGui::SetCursorPos(ImVec2((display_w - center_w)/2, 50));
            ImGui::BeginChild("SettingsCenter", ImVec2(center_w, 600));
            
            ImGui::SetWindowFontScale(1.3f);
            ImGui::Text("Ajustes de %s", active_profile.name.c_str());
            ImGui::SetWindowFontScale(1.0f);
            ImGui::Spacing(); ImGui::Separator(); ImGui::Spacing();
            
            ImGui::TextDisabled("MODELO DE INFERENCIA");
            char mpath[512]; strncpy(mpath, active_profile.model_path.c_str(), 512);
            ImGui::InputText("##ruta", mpath, IM_ARRAYSIZE(mpath));
            active_profile.model_path = mpath;
            
            ImGui::SameLine();
            if (ImGui::Button(ICON_FA_FOLDER_OPEN)) {
                std::string path = OpenFileDialog();
                if (!path.empty()) active_profile.model_path = path;
            }
            
            ImGui::Spacing();
            ImGui::TextDisabled("RENDIMIENTO");
            ImGui::SliderInt("Hilos CPU", &active_profile.threads, 1, 16);
            ImGui::SliderInt("Ventana Contexto", &active_profile.ctx, 512, 16384);
            
            ImGui::Spacing(); ImGui::Spacing();
            ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0.2f, 0.4f, 0.8f, 1.0f));
            ImGui::PushStyleColor(ImGuiCol_ButtonHovered, ImVec4(0.3f, 0.5f, 0.9f, 1.0f));
            if (ImGui::Button(ICON_FA_CHECK " Guardar y chatear", ImVec2(center_w, 50))) {
                for(auto& p : profiles) { if(p.name == active_profile.name) p = active_profile; }
                
                std::ofstream out(GetResourcesDir() + "\\profiles.txt");
                for (const auto& p : profiles) {
                    out << p.name << "\n" << p.model_path << "\n" << p.threads << "\n" << p.ctx << "\n";
                }
                out.close();
                
                current_view = VIEW_CHAT;
            }
            ImGui::PopStyleColor(2);
            
            ImGui::EndChild();

        } else if (current_view == VIEW_CHAT) {
            
            // Cargar modelo si no está cargado
            static bool model_loaded = false;
            static std::string last_model = "";
            if (last_model != active_profile.model_path) {
                engine.unload_model();
                InferenceConfig cfg; 
                cfg.model_path = active_profile.model_path;
                cfg.n_threads = active_profile.threads;
                cfg.n_ctx = active_profile.ctx;
                engine.load_model(cfg);
                last_model = active_profile.model_path;
                model_loaded = true;
                chat_messages.clear();
            }

            float input_h = 70.0f;
            float chat_h = display_h - header_h - input_h - 20.0f;
            float chat_w = (display_w * 0.7f > 800) ? 800 : display_w * 0.7f;
            float chat_x = (display_w - chat_w) / 2.0f;

            ImGui::SetCursorPos(ImVec2(chat_x, 0));
            ImGui::BeginChild("ChatWindow", ImVec2(chat_w, chat_h), false, ImGuiWindowFlags_NoScrollbar);
            
            ImGui::BeginChild("Scroll", ImVec2(chat_w, chat_h), false, ImGuiWindowFlags_NoScrollbar); // No scrollbar visible for cleaner look
            
            ImDrawList* draw_list = ImGui::GetWindowDrawList();
            
            if (chat_messages.empty()) {
                ImGui::SetCursorPosY(chat_h / 2 - 30);
                ImGui::SetCursorPosX(chat_w / 2 - 100);
                ImGui::TextDisabled(ICON_FA_WAND_MAGIC_SPARKLES " ¿En qué te ayudo hoy?");
            }

            for (const auto& msg : chat_messages) {
                std::string display_text = msg.text;
                if (!msg.is_user) {
                    size_t start_pos = 0;
                    while ((start_pos = display_text.find("<think>")) != std::string::npos) {
                        size_t end_pos = display_text.find("</think>", start_pos);
                        if (end_pos != std::string::npos) {
                            display_text.erase(start_pos, end_pos - start_pos + 8);
                        } else {
                            display_text.erase(start_pos);
                            break;
                        }
                    }
                    if (display_text.empty()) display_text = "Pensando...";
                }

                ImGui::PushTextWrapPos(chat_w * 0.8f);
                ImVec2 txt_size = ImGui::CalcTextSize(display_text.c_str(), nullptr, false, chat_w * 0.8f);
                ImGui::PopTextWrapPos();
                
                float bubble_pad_x = 16.0f;
                float bubble_pad_y = 12.0f;
                float total_w = txt_size.x + bubble_pad_x * 2;
                float total_h = txt_size.y + bubble_pad_y * 2;
                
                ImVec2 cursor_pos = ImGui::GetCursorScreenPos();
                float align_x = msg.is_user ? (chat_w - total_w) : 0.0f;
                
                ImVec2 p_min = ImVec2(cursor_pos.x + align_x, cursor_pos.y);
                ImVec2 p_max = ImVec2(p_min.x + total_w, p_min.y + total_h);
                
                ImU32 col = msg.is_user ? IM_COL32(50, 50, 55, 255) : IM_COL32(35, 35, 38, 255);
                draw_list->AddRectFilled(p_min, p_max, col, 16.0f);
                
                ImGui::SetCursorScreenPos(ImVec2(p_min.x + bubble_pad_x, p_min.y + bubble_pad_y));
                ImGui::PushTextWrapPos(p_min.x + bubble_pad_x + txt_size.x);
                ImGui::TextUnformatted(display_text.c_str());
                ImGui::PopTextWrapPos();
                
                ImGui::SetCursorScreenPos(ImVec2(cursor_pos.x, p_max.y + 15.0f));
            }

            // Animacion loading
            if (engine.is_generating()) {
                float time = (float)glfwGetTime() * 5.0f;
                float dot1 = sinf(time) * 3.0f;
                float dot2 = sinf(time - 0.5f) * 3.0f;
                float dot3 = sinf(time - 1.0f) * 3.0f;
                
                ImVec2 cur = ImGui::GetCursorScreenPos();
                ImU32 col = IM_COL32(200, 200, 200, 255);
                draw_list->AddCircleFilled(ImVec2(cur.x + 20, cur.y + 10 + dot1), 4.0f, col);
                draw_list->AddCircleFilled(ImVec2(cur.x + 35, cur.y + 10 + dot2), 4.0f, col);
                draw_list->AddCircleFilled(ImVec2(cur.x + 50, cur.y + 10 + dot3), 4.0f, col);
                ImGui::SetCursorScreenPos(ImVec2(cur.x, cur.y + 40));
                needs_scroll = true;
            }

            if (needs_scroll || ImGui::GetScrollY() >= ImGui::GetScrollMaxY()) {
                ImGui::SetScrollHereY(1.0f);
                needs_scroll = false;
            }
            ImGui::EndChild();
            ImGui::EndChild();
            
            // Input inferior corregido pos relativo
            ImGui::SetCursorPos(ImVec2(chat_x, chat_h + 5.0f));
            ImGui::BeginChild("InputArea", ImVec2(chat_w, input_h), false, ImGuiWindowFlags_NoScrollbar);
            
            float btn_size = 50.0f;
            float input_w = chat_w - btn_size - 15.0f;
            
            ImGui::PushStyleColor(ImGuiCol_FrameBg, ImVec4(0.12f, 0.12f, 0.13f, 1.0f));
            ImGui::SetCursorPos(ImVec2(0, 10));
            
            bool enter_pressed = ImGui::InputTextMultiline("##Prompt", prompt_buffer, IM_ARRAYSIZE(prompt_buffer), ImVec2(input_w, 50.0f), ImGuiInputTextFlags_EnterReturnsTrue | ImGuiInputTextFlags_CtrlEnterForNewLine);
            ImGui::PopStyleColor();
            
            ImGui::SameLine(0, 15.0f);
            ImGui::SetCursorPosY(10);
            ImGui::PushStyleVar(ImGuiStyleVar_FramePadding, ImVec2(0,0)); // Corregir deformacion botones
            
            if (!engine.is_generating()) {
                ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0.2f, 0.2f, 0.25f, 1.0f));
                if (ImGui::Button(ICON_FA_PAPER_PLANE, ImVec2(btn_size, 50.0f)) || enter_pressed) {
                    if (prompt_buffer[0] != '\0') {
                        std::string p = prompt_buffer;
                        chat_messages.push_back({true, p});
                        engine.generate(p);
                        prompt_buffer[0] = '\0';
                        ImGui::SetKeyboardFocusHere(-1);
                        needs_scroll = true;
                    }
                }
                ImGui::PopStyleColor();
            } else {
                ImGui::PushStyleColor(ImGuiCol_Button, ImVec4(0.3f, 0.1f, 0.1f, 1.0f));
                ImGui::PushStyleColor(ImGuiCol_Text, ImVec4(1.0f, 0.4f, 0.4f, 1.0f));
                if (ImGui::Button(ICON_FA_STOP, ImVec2(btn_size, 50.0f))) {
                    engine.stop();
                }
                ImGui::PopStyleColor(2);
            }
            ImGui::PopStyleVar();
            
            ImGui::EndChild();
        }

        ImGui::EndChild(); // Content
        ImGui::End(); // MainUI
        ImGui::PopStyleVar();

        ImGui::Render();
        glViewport(0, 0, display_w, display_h);
        glClearColor(0.08f, 0.08f, 0.09f, 1.0f);
        glClear(GL_COLOR_BUFFER_BIT);
        ImGui_ImplOpenGL3_RenderDrawData(ImGui::GetDrawData());

        glfwSwapBuffers(window);
    }

    engine.unload_model();
    ImGui_ImplOpenGL3_Shutdown();
    ImGui_ImplGlfw_Shutdown();
    ImGui::DestroyContext();

    glfwDestroyWindow(window);
    glfwTerminate();
    return 0;
}
