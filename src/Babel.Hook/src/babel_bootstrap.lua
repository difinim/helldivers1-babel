-- Helldivers 1 Babel - In-Game Lua Bootstrap Script
-- Intercepts text chat, handles outgoing translation tags, and injects incoming messages

local clamp = math.clamp or function(val, min_val, max_val)
    if val < min_val then return min_val end
    if val > max_val then return max_val end
    return val
end

if not _G.__babel_bootstrap_done then
    _G.__babel_bootstrap_done = true

    if _G._babel_log then
        _G._babel_log("__babel_bootstrap: Initializing Babel Lua runtime...")
    end

    -- Resilient active chat resolution helper
    _G.__babel_get_chat = function()
        if _G.__babel_active_chat then
            return _G.__babel_active_chat
        end
        if FlowCallbacks and FlowCallbacks.current_state and FlowCallbacks.current_state.text_chat then
            _G.__babel_active_chat = FlowCallbacks.current_state.text_chat
            return _G.__babel_active_chat
        end
        return nil
    end

    -- Helper: Resolve exact vanilla player color (GameSettings.player_colors * 1.4)
    local function get_vanilla_player_color(player_index)
        if GameSettings and GameSettings.player_colors and GameSettings.player_colors[player_index] then
            local c = GameSettings.player_colors[player_index]
            return math.floor(clamp((c.y or 180) * 1.4, 0, 255)),
                   math.floor(clamp((c.z or 180) * 1.4, 0, 255)),
                   math.floor(clamp((c.w or 180) * 1.4, 0, 255))
        end
        return 255, 255, 255
    end

    -- In-memory outgoing message history (session-only, max 20 entries)
    local MAX_OUTGOING_HISTORY = 20

    local function push_outgoing_history(chat, text)
        if not chat or not text or type(text) ~= "string" or text == "" or string.match(text, "^%s*$") then
            return
        end
        chat.outgoing_history = chat.outgoing_history or _G.TEXT_CHAT_OUTGOING_HISTORY or {}
        if chat.outgoing_history[1] ~= text then
            table.insert(chat.outgoing_history, 1, text)
            while #chat.outgoing_history > MAX_OUTGOING_HISTORY do
                table.remove(chat.outgoing_history)
            end
            _G.TEXT_CHAT_OUTGOING_HISTORY = chat.outgoing_history
        end
        chat.outgoing_history_index = 0
        chat.outgoing_draft = nil
    end

    local function handle_history_navigation(chat, up_pressed, down_pressed)
        if up_pressed then
            local hist = chat.outgoing_history or _G.TEXT_CHAT_OUTGOING_HISTORY
            if not hist then
                hist = {}
                chat.outgoing_history = hist
                _G.TEXT_CHAT_OUTGOING_HISTORY = hist
            end
            if hist and #hist > 0 then
                if not chat.outgoing_history_index or chat.outgoing_history_index == 0 then
                    chat.outgoing_draft = chat.text or ""
                    chat.outgoing_history_index = 0
                end
                if chat.outgoing_history_index < #hist then
                    chat.outgoing_history_index = chat.outgoing_history_index + 1
                    chat.text = hist[chat.outgoing_history_index] or ""
                    if chat.id_state then
                        chat.id_state.marker = #chat.text + 1
                        chat.id_state.timer = 0.5
                    end
                    chat.time = 0
                    chat.input_scroll_x = 0
                    return true
                end
            end
        elseif down_pressed then
            local hist = chat.outgoing_history or _G.TEXT_CHAT_OUTGOING_HISTORY
            if hist and chat.outgoing_history_index and chat.outgoing_history_index > 0 then
                chat.outgoing_history_index = chat.outgoing_history_index - 1
                if chat.outgoing_history_index == 0 then
                    chat.text = chat.outgoing_draft or ""
                    chat.outgoing_draft = nil
                else
                    chat.text = hist[chat.outgoing_history_index] or ""
                end
                if chat.id_state then
                    chat.id_state.marker = #(chat.text or "") + 1
                    chat.id_state.timer = 0.5
                end
                chat.time = 0
                chat.input_scroll_x = 0
                return true
            end
        end
        return false
    end

    -- Input box horizontal scroll sliding window (HOME/END/Left/Right/IME)
    local INPUT_MARGIN_LEFT = 10
    local INPUT_MARGIN_RIGHT = 25
    local INPUT_BOX_WIDTH = 500

    local function calculate_input_text_x(chat, total_width, prefix_width, box_width, margin_left, ime_width)
        box_width = box_width or INPUT_BOX_WIDTH
        margin_left = margin_left or INPUT_MARGIN_LEFT
        local max_visible_span = box_width - margin_left - INPUT_MARGIN_RIGHT -- 465 px

        if total_width <= max_visible_span then
            if chat then
                chat.input_scroll_x = 0
            end
            return margin_left
        end

        local scroll_x = (chat and chat.input_scroll_x) or 0
        local cursor_x = prefix_width or 0
        if ime_width and ime_width > 0 then
            cursor_x = cursor_x + ime_width
        end

        if cursor_x < scroll_x then
            scroll_x = cursor_x
        elseif cursor_x > scroll_x + max_visible_span then
            scroll_x = cursor_x - max_visible_span
        end

        local max_scroll = math.max(0, total_width - max_visible_span)
        scroll_x = clamp(scroll_x, 0, max_scroll)
        if chat then
            chat.input_scroll_x = scroll_x
        end

        return margin_left - scroll_x
    end

    local function compute_input_scroll_dx(chat)
        if not chat or not chat.text or not chat.id_state or not chat.input_hd_gui then
            return 0
        end
        if not FontSettings or not FontSettings.fonts or not FontSettings.fonts.chat then
            return 0
        end

        local font_cfg = FontSettings.fonts.chat
        local marker = chat.id_state.marker or (#chat.text + 1)
        local prefix = chat.text
        if marker <= #chat.text and rawget(_G, "Utf8") and Utf8.location then
            local ok_loc, loc = pcall(Utf8.location, chat.text, marker)
            if ok_loc and loc and loc >= 1 then
                prefix = string.sub(chat.text, 1, loc - 1)
            end
        end

        local ime_reading = (Window and Window.get_ime_string and Window.IME_READING_STRING and Window.get_ime_string(Window.IME_READING_STRING)) or ""
        local ime_comp = (Window and Window.get_ime_string and Window.IME_COMPOSITION_STRING and Window.get_ime_string(Window.IME_COMPOSITION_STRING)) or ""
        local full_text = chat.text .. ime_reading .. ime_comp

        local ok_tot, total_w = pcall(function()
            local w = chat.input_hd_gui:get_text_extents(full_text, font_cfg.font, 24, font_cfg.material)
            return w
        end)
        if not ok_tot or not total_w then
            return 0
        end

        local prefix_w = 0
        local ok_pre, pre_ext = pcall(function()
            local _, _, ext = chat.input_hd_gui:get_text_extents(prefix, font_cfg.font, 24, font_cfg.material)
            return ext
        end)
        if ok_pre and pre_ext and pre_ext.x then
            prefix_w = pre_ext.x
        end

        local ime_w = 0
        if #ime_reading > 0 then
            local ok_r, r_ext = pcall(function()
                local _, _, ext = chat.input_hd_gui:get_text_extents(ime_reading, font_cfg.font, 24, font_cfg.material)
                return ext
            end)
            if ok_r and r_ext and r_ext.x then
                ime_w = r_ext.x
            end
        elseif #ime_comp > 0 then
            local ok_c, c_ext = pcall(function()
                local _, _, ext = chat.input_hd_gui:get_text_extents(ime_comp, font_cfg.font, 24, font_cfg.material)
                return ext
            end)
            if ok_c and c_ext and c_ext.x then
                ime_w = c_ext.x
            end
        end

        local vanilla_x = INPUT_MARGIN_LEFT + math.min(INPUT_BOX_WIDTH - (total_w + 20), 0)
        local fixed_x = calculate_input_text_x(chat, total_w, prefix_w, INPUT_BOX_WIDTH, INPUT_MARGIN_LEFT, ime_w)
        return fixed_x - vanilla_x
    end

    _G.__babel_hook_chat = function(TC)
        if not TC or TC.__babel_hooked then return end
        TC.__babel_hooked = true

        if _G._babel_log then
            _G._babel_log("__babel_hook_chat: Hooking TextChat class successfully.")
        end

        -- 1. Hook update: captures active TextChat instance, handles Up/Down history & horizontal input scroll fix
        local orig_update = TC.update
        TC.update = function(self, dt)
            _G.__babel_active_chat = self

            -- Up/Down arrow outgoing history navigation (yields only if external ModChatCommands implements handle_history_navigation)
            local mod_cmds = rawget(_G, "ModChatCommands")
            local has_external_history = (type(mod_cmds) == "table" and mod_cmds.handle_history_navigation ~= nil)
            if self.active and not has_external_history and Keyboard and Keyboard.button_index and Keyboard.pressed then
                local up_idx = Keyboard.button_index("up")
                local down_idx = Keyboard.button_index("down")
                local up_pressed = up_idx and Keyboard.pressed(up_idx)
                local down_pressed = down_idx and Keyboard.pressed(down_idx)
                if up_pressed or down_pressed then
                    local ok_nav, nav_err = pcall(handle_history_navigation, self, up_pressed, down_pressed)
                    if not ok_nav and _G._babel_log then
                        _G._babel_log("handle_history_navigation error: " .. tostring(nav_err))
                    end
                end
            end

            -- Horizontal input scroll fix for HOME/END/Left/Right (yields only if external ModChatScrollFix implements calculate_text_x)
            local mod_scroll = rawget(_G, "ModChatScrollFix")
            local has_external_scroll = (type(mod_scroll) == "table" and mod_scroll.calculate_text_x ~= nil)
            if self.active and self.input_hd_gui and not has_external_scroll then
                local gui = self.input_hd_gui
                local orig_gui_text = gui.text
                local orig_gui_rect = gui.rect
                local dx_computed = false
                local dx = 0

                gui.text = function(g, str, pos, ...)
                    if not dx_computed then
                        dx_computed = true
                        local ok_dx, val = pcall(compute_input_scroll_dx, self)
                        if ok_dx and type(val) == "number" then
                            dx = val
                        end
                    end
                    if dx ~= 0 and pos and Vector3 then
                        pos = pos + Vector3(dx, 0, 0)
                    end
                    return orig_gui_text(g, str, pos, ...)
                end

                gui.rect = function(g, pos, ...)
                    if dx_computed and dx ~= 0 and pos and Vector3 then
                        pos = pos + Vector3(dx, 0, 0)
                    end
                    return orig_gui_rect(g, pos, ...)
                end

                local ok, res = pcall(orig_update, self, dt)
                gui.text = orig_gui_text
                gui.rect = orig_gui_rect
                if not ok then
                    error(res)
                end
                return res
            end

            return orig_update(self, dt)
        end

        -- 2. Hook init, get_state, start_typing, stop_typing: preserve/reset outgoing history & scroll offset
        local orig_init = TC.init
        TC.init = function(self, world_proxy, viewport, players, network_router, event_delegate, saved_state, ...)
            _G.__babel_active_chat = self
            local res = orig_init(self, world_proxy, viewport, players, network_router, event_delegate, saved_state, ...)
            self.outgoing_history = (saved_state and saved_state.outgoing_history) or _G.TEXT_CHAT_OUTGOING_HISTORY or {}
            _G.TEXT_CHAT_OUTGOING_HISTORY = self.outgoing_history
            self.outgoing_history_index = 0
            self.outgoing_draft = nil
            self.input_scroll_x = (saved_state and saved_state.input_scroll_x) or 0
            return res
        end

        if TC.get_state then
            local orig_get_state = TC.get_state
            TC.get_state = function(self, ...)
                local state = orig_get_state(self, ...)
                if type(state) == "table" then
                    state.outgoing_history = self.outgoing_history or _G.TEXT_CHAT_OUTGOING_HISTORY
                    state.input_scroll_x = self.input_scroll_x or 0
                end
                return state
            end
        end

        if TC.start_typing then
            local orig_start_typing = TC.start_typing
            TC.start_typing = function(self, ...)
                local res = orig_start_typing(self, ...)
                self.outgoing_history_index = 0
                self.outgoing_draft = nil
                self.input_scroll_x = 0
                return res
            end
        end

        if TC.stop_typing then
            local orig_stop_typing = TC.stop_typing
            TC.stop_typing = function(self, ...)
                local res = orig_stop_typing(self, ...)
                self.outgoing_history_index = 0
                self.outgoing_draft = nil
                self.input_scroll_x = 0
                return res
            end
        end

        -- 2b. Safe UTF-8 short_text crash protection for long/multi-byte messages
        TC.short_text = function(self, msg)
            if not msg or type(msg) ~= "string" or msg == "" then
                return msg or ""
            end
            if not self or not self.world_hd_gui or not FontSettings or not FontSettings.fonts or not FontSettings.fonts.chat then
                return msg
            end
            local font_cfg = FontSettings.fonts.chat
            local ok, ext_x = pcall(function()
                local w = self.world_hd_gui:get_text_extents(msg, font_cfg.font, 24, font_cfg.material)
                return w
            end)
            if ok and ext_x and ext_x > 200 then
                local ratio = ext_x / 200
                local len = #msg
                local est = math.max(1, math.min(len, math.floor(len / ratio + 0.5)))
                if rawget(_G, "Utf8") and Utf8.location then
                    local loc_ok, loc = pcall(Utf8.location, msg, est)
                    if loc_ok and loc and loc > 1 and loc <= len then
                        return string.sub(msg, 1, loc - 1) .. "..."
                    end
                end
                return string.sub(msg, 1, math.max(1, math.min(len, est))) .. "..."
            end
            return msg
        end

        -- 3. Outgoing chat interception (send_text)
        local orig_send_text = TC.send_text
        TC.send_text = function(self, text)
            _G.__babel_active_chat = self
            if text and type(text) == "string" and text ~= "" then
                push_outgoing_history(self, text)
            end
            if _babel_is_connected and _babel_is_connected() and text and type(text) == "string" then
                local typing_player = (self.get_typing_player and self:get_typing_player()) or nil
                local p_idx = (typing_player and typing_player.player_index) or 1
                local p_name = "Player"
                if typing_player then
                    if typing_player.player_go and typing_player.player_go.get then
                        p_name = typing_player.player_go:get("name") or typing_player.name or p_name
                    else
                        p_name = typing_player.name or p_name
                    end
                end
                local r, g, b = get_vanilla_player_color(p_idx)

                if string.find(text, ">>") then
                    if _G._babel_log then
                        _G._babel_log("Outgoing translation intercepted: " .. tostring(text))
                    end
                    _babel_on_outgoing(p_idx, p_name, text, r, g, b)
                    self:stop_typing()
                    return
                else
                    -- Standard outgoing message (without >>): notify Babel to register outbound text
                    if _babel_on_outgoing then
                        _babel_on_outgoing(p_idx, p_name, text, r, g, b)
                    end
                end
            end
            -- Fail-open pass-through: unmodified vanilla dispatch
            orig_send_text(self, text)
        end

        -- 4. Incoming chat interception (rpc_text_chat)
        local orig_rpc_text_chat = TC.rpc_text_chat
        TC.rpc_text_chat = function(self, sender_peer_id, player_index, message)
            _G.__babel_active_chat = self
            -- Transparent Pass-Through: always let vanilla game render immediately
            orig_rpc_text_chat(self, sender_peer_id, player_index, message)

            if _babel_is_connected and _babel_is_connected() and message and type(message) == "string" then
                local p_name = "Player"
                local r, g, b = 255, 255, 255
                if self.players then
                    for _, p in ipairs(self.players) do
                        if p.player_index == player_index then
                            if p.player_go and p.player_go.get then
                                p_name = p.player_go:get("name") or p.name or p_name
                            else
                                p_name = p.name or p_name
                            end
                            break
                        end
                    end
                end
                if GameSettings and GameSettings.player_colors and GameSettings.player_colors[player_index] then
                    local c = GameSettings.player_colors[player_index]
                    r = math.floor(clamp((c.y or 180) * 1.4, 0, 255))
                    g = math.floor(clamp((c.z or 180) * 1.4, 0, 255))
                    b = math.floor(clamp((c.w or 180) * 1.4, 0, 255))
                end

                local my_peer = (Network and Network.peer_id and Network.peer_id()) or "local"
                local typing_player = (self.get_typing_player and self:get_typing_player()) or nil
                local is_local = (my_peer ~= "local" and tostring(sender_peer_id) == tostring(my_peer)) or
                                 (typing_player and typing_player.player_index == player_index) or false

                if _G._babel_log then
                    _G._babel_log("Incoming chat intercepted: [P" .. tostring(player_index) .. " " .. tostring(p_name) .. "] " .. tostring(message) .. " (local=" .. tostring(is_local) .. ")")
                end
                _babel_on_incoming(tostring(sender_peer_id), player_index, p_name, r, g, b, message, is_local)
            end
        end
    end

    -- 5. Inject translated message into in-game chat widget history
    _G.__babel_inject_chat = function(p_idx, p_name, r, g, b, msg, play_sound)
        local chat = _G.__babel_get_chat()
        if not chat or not chat.history then
            if _G._babel_log then
                _G._babel_log("__babel_inject_chat: chat widget or history not ready.")
            end
            return
        end
        local my_peer = (Network and Network.peer_id and Network.peer_id()) or "local"
        local entry = {
            peer_id = my_peer,
            always_show = true,
            avatar_unit = nil,
            player_name = p_name,
            text = p_name .. ": " .. msg,
            short_text = (chat.short_text and chat:short_text(msg)) or msg,
            time_stamp = _G.GAME_TIME or os.clock(),
            player_color = { r, g, b }
        }
        table.insert(chat.history, 1, entry)
        if #chat.history > 100 then
            chat.history[#chat.history] = nil
        end
        if chat.history_hd_gui then
            chat.history_hd_gui.is_dirty = true
        end
        if play_sound and chat.play_chat_sound then
            chat:play_chat_sound()
        end
        if _G._babel_log then
            _G._babel_log("__babel_inject_chat: injected into history: " .. tostring(msg))
        end
    end

    -- 6. Macro & translated chat broadcast over network RPC
    _G.__babel_broadcast_chat = function(p_idx, msg, record_in_history)
        local chat = _G.__babel_get_chat()
        if not chat then
            if _G._babel_log then
                _G._babel_log("__babel_broadcast_chat: chat widget not available.")
            end
            return
        end
        if record_in_history and msg and type(msg) == "string" and msg ~= "" then
            push_outgoing_history(chat, msg)
        end
        local typing_p = (chat.get_typing_player and chat:get_typing_player()) or nil
        local actual_idx = (typing_p and typing_p.player_index) or p_idx or 1
        local sent = false
        if chat.network_router and chat.network_router.transmit_to_all then
            chat.network_router:transmit_to_all("rpc_text_chat", actual_idx, msg)
            sent = true
        end
        if not sent and chat.rpc_text_chat then
            local my_peer = (Network and Network.peer_id and Network.peer_id()) or "local"
            chat:rpc_text_chat(my_peer, actual_idx, msg)
            sent = true
        end
        if _G._babel_log then
            _G._babel_log("__babel_broadcast_chat: dispatched for P" .. tostring(actual_idx) .. ": " .. tostring(msg) .. " (sent=" .. tostring(sent) .. ")")
        end
    end

    -- 7. Hook NetworkSessionHandler to detect guest players joining
    _G.__babel_pending_join_names = _G.__babel_pending_join_names or {}

    local function capture_join_request(state_class)
        if not state_class or state_class.__babel_join_hooked then return end
        state_class.__babel_join_hooked = true
        local orig_rpc = state_class.rpc_on_join_session_request
        if orig_rpc then
            state_class.rpc_on_join_session_request = function(self, sender_peer_id, state_name, seed, player_name, num_local_players)
                pcall(function()
                    if sender_peer_id and player_name then
                        _G.__babel_pending_join_names[tostring(sender_peer_id)] = tostring(player_name)
                    end
                end)
                return orig_rpc(self, sender_peer_id, state_name, seed, player_name, num_local_players)
            end
        end
    end

    _G.__babel_hook_network = function(NSH)
        if not NSH or NSH.__babel_hooked then return end
        NSH.__babel_hooked = true

        if _G._babel_log then
            _G._babel_log("__babel_hook_network: Hooking NetworkSessionHandler successfully.")
        end

        local orig_add_peer = NSH.add_peer
        NSH.add_peer = function(self, peer_id)
            orig_add_peer(self, peer_id)

            pcall(function()
                if _babel_is_connected and _babel_is_connected() and peer_id then
                    local my_peer = (Network and Network.peer_id and Network.peer_id()) or "local"
                    local is_host = (NetworkGlobal and NetworkGlobal.lobby and NetworkGlobal.lobby.is_host and NetworkGlobal.lobby:is_host()) or false
                    local is_remote = (tostring(peer_id) ~= tostring(my_peer))

                    local is_public = true
                    if NetworkGlobal and NetworkGlobal.lobby and NetworkGlobal.lobby.get_data then
                        local priv = NetworkGlobal.lobby:get_data("privacy")
                        if priv ~= nil then
                            is_public = (priv == 1 or priv == "1" or (GameSettings and GameSettings.room_privacy_settings and priv == GameSettings.room_privacy_settings.public))
                        elseif SaveManager and SaveManager.get then
                            local saved_priv = SaveManager:get("privacy_setting")
                            if saved_priv ~= nil then
                                is_public = (saved_priv == 1 or saved_priv == "1" or (GameSettings and GameSettings.room_privacy_settings and saved_priv == GameSettings.room_privacy_settings.public))
                            end
                        end
                    elseif SaveManager and SaveManager.get then
                        local saved_priv = SaveManager:get("privacy_setting")
                        if saved_priv ~= nil then
                            is_public = (saved_priv == 1 or saved_priv == "1" or (GameSettings and GameSettings.room_privacy_settings and saved_priv == GameSettings.room_privacy_settings.public))
                        end
                    end

                    if is_host and is_remote then
                        local p_name = (_G.__babel_pending_join_names and _G.__babel_pending_join_names[tostring(peer_id)]) or "Player"
                        if _G._babel_log then
                            _G._babel_log("Guest player joined session as host: peer=" .. tostring(peer_id) .. ", name=" .. tostring(p_name) .. ", public=" .. tostring(is_public))
                        end
                        if _babel_on_player_joined then
                            _babel_on_player_joined(tostring(peer_id), tostring(p_name), is_host, is_public)
                        end
                    end
                end
            end)
        end
    end

    -- 8. Periodic Hook Check
    _G.__babel_check_hook = function()
        if _G.TextChat and not _G.TextChat.__babel_hooked then
            _G.__babel_hook_chat(_G.TextChat)
        end
        if _G.NetworkSessionHandler and not _G.NetworkSessionHandler.__babel_hooked then
            _G.__babel_hook_network(_G.NetworkSessionHandler)
        end
        if _G.StateGame and not _G.StateGame.__babel_join_hooked then
            capture_join_request(_G.StateGame)
        end
        if _G.StateMenu and not _G.StateMenu.__babel_join_hooked then
            capture_join_request(_G.StateMenu)
        end
        if _G.StateMissionStart and not _G.StateMissionStart.__babel_join_hooked then
            capture_join_request(_G.StateMissionStart)
        end
        if _G.StateMissionEnd and not _G.StateMissionEnd.__babel_join_hooked then
            capture_join_request(_G.StateMissionEnd)
        end
    end
end

if _G.__babel_check_hook then
    _G.__babel_check_hook()
elseif _G.TextChat and not _G.TextChat.__babel_hooked then
    _G.__babel_hook_chat(_G.TextChat)
end
