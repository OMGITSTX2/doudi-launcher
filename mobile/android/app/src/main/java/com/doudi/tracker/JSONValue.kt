package com.doudi.tracker

sealed class JSONValue {
    data object Null : JSONValue()
    data class Bool(val value: Boolean) : JSONValue()
    data class Number(val value: Double) : JSONValue()
    data class Str(val value: String) : JSONValue()
    data class Arr(val value: List<JSONValue>) : JSONValue()
    data class Obj(val value: Map<String, JSONValue>) : JSONValue()

    val stringValue: String? get() = (this as? Str)?.value
    val intValue: Int? get() = when (this) {
        is Number -> value.toInt()
        is Str -> value.toIntOrNull()
        else -> null
    }
    val boolValue: Boolean? get() = (this as? Bool)?.value
    val arrayValue: List<JSONValue>? get() = (this as? Arr)?.value
    val objectValue: Map<String, JSONValue>? get() = (this as? Obj)?.value

    val stringsValue: List<String> get() = (arrayValue ?: emptyList()).mapNotNull { it.stringValue }

    fun dataText(): String = serialize(this)

    companion object {
        fun strings(values: List<String>): JSONValue = Arr(values.map { Str(it) })

        fun parse(text: String): JSONValue? = try { Parser(text).parse() } catch (e: Exception) { null }

        private class Parser(private val s: String) {
            private var i = 0
            fun parse(): JSONValue {
                skipWs()
                val v = parseValue()
                skipWs()
                return v
            }
            private fun skipWs() { while (i < s.length && s[i].isWhitespace()) i++ }
            private fun parseValue(): JSONValue {
                skipWs()
                if (i >= s.length) throw Exception("unexpected end")
                return when (s[i]) {
                    'n' -> { expect("null"); Null }
                    't' -> { expect("true"); Bool(true) }
                    'f' -> { expect("false"); Bool(false) }
                    '"' -> Str(parseString())
                    '{' -> parseObject()
                    '[' -> parseArray()
                    else -> parseNumber()
                }
            }
            private fun expect(lit: String) {
                if (!s.startsWith(lit, i)) throw Exception("expected $lit")
                i += lit.length
            }
            private fun parseString(): String {
                if (s[i] != '"') throw Exception("expected string")
                i++
                val sb = StringBuilder()
                while (i < s.length) {
                    val c = s[i++]
                    if (c == '"') return sb.toString()
                    if (c == '\\') {
                        if (i >= s.length) throw Exception("bad escape")
                        val e = s[i++]
                        when (e) {
                            '"' -> sb.append('"'); '\\' -> sb.append('\\'); '/' -> sb.append('/')
                            'b' -> sb.append('\b'); 'f' -> sb.append('\u000C'); 'n' -> sb.append('\n')
                            'r' -> sb.append('\r'); 't' -> sb.append('\t')
                            'u' -> {
                                val hex = s.substring(i, i + 4)
                                sb.append(hex.toInt(16).toChar())
                                i += 4
                            }
                            else -> throw Exception("bad escape")
                        }
                    } else sb.append(c)
                }
                throw Exception("unterminated string")
            }
            private fun parseObject(): JSONValue {
                i++ // {
                skipWs()
                val map = linkedMapOf<String, JSONValue>()
                if (i < s.length && s[i] == '}') { i++; return Obj(map) }
                while (true) {
                    skipWs()
                    if (s[i] != '"') throw Exception("expected key")
                    val key = parseString()
                    skipWs()
                    if (i >= s.length || s[i] != ':') throw Exception("expected colon")
                    i++
                    val v = parseValue()
                    map[key] = v
                    skipWs()
                    if (i < s.length && s[i] == ',') { i++; continue }
                    if (i < s.length && s[i] == '}') { i++; break }
                    throw Exception("expected comma or brace")
                }
                return Obj(map)
            }
            private fun parseArray(): JSONValue {
                i++ // [
                skipWs()
                val list = mutableListOf<JSONValue>()
                if (i < s.length && s[i] == ']') { i++; return Arr(list) }
                while (true) {
                    val v = parseValue()
                    list.add(v)
                    skipWs()
                    if (i < s.length && s[i] == ',') { i++; continue }
                    if (i < s.length && s[i] == ']') { i++; break }
                    throw Exception("expected comma or bracket")
                }
                i++
                return Arr(list)
            }
            private fun parseNumber(): JSONValue {
                val start = i
                while (i < s.length && (s[i].isDigit() || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++
                val numStr = s.substring(start, i)
                val d = numStr.toDoubleOrNull() ?: throw Exception("bad number")
                return Number(d)
            }
        }

        private fun serialize(v: JSONValue): String = when (v) {
            is Null -> "null"
            is Bool -> if (v.value) "true" else "false"
            is Number -> {
                val d = v.value
                if (d == d.toLong().toDouble() && Math.abs(d) < 9e15) d.toLong().toString() else d.toString()
            }
            is Str -> "\"" + escape(v.value) + "\""
            is Arr -> "[" + v.value.joinToString(",") { serialize(it) } + "]"
            is Obj -> "{" + v.value.entries.sortedBy { it.key }.joinToString(",") { "\"" + escape(it.key) + "\":" + serialize(it.value) } + "}"
        }

        private fun escape(s: String): String {
            val sb = StringBuilder()
            for (c in s) {
                when (c) {
                    '"' -> sb.append("\\\"")
                    '\\' -> sb.append("\\\\")
                    '\n' -> sb.append("\\n")
                    '\r' -> sb.append("\\r")
                    '\t' -> sb.append("\\t")
                    '\b' -> sb.append("\\b")
                    '\u000C' -> sb.append("\\f")
                    else -> {
                        if (c.code < 0x20) sb.append("\\u%04x".format(c.code))
                        else sb.append(c)
                    }
                }
            }
            return sb.toString()
        }
    }
}
