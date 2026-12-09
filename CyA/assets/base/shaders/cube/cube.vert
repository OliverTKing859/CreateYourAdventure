#version 450

layout(push_constant, row_major) uniform Transform
{
    mat4 model;
    mat4 view;
    mat4 projection;
} transform;

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec2 inUv;

layout(location = 0) out vec2 fragUv;

void main()
{
    gl_Position = vec4(inPosition, 1.0) * transform.model * transform.view * transform.projection;
    fragUv = inUv;
}